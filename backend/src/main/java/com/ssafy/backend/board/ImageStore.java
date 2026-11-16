package com.ssafy.backend.board;

import com.ssafy.backend.board.BoardRepository.StoredImage;
import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.io.UncheckedIOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.Locale;
import java.util.Map;
import java.util.Optional;
import java.util.UUID;
import java.util.concurrent.atomic.AtomicBoolean;
import java.util.regex.Pattern;
import javax.imageio.ImageIO;
import javax.imageio.ImageReadParam;
import javax.imageio.ImageReader;
import javax.imageio.stream.MemoryCacheImageInputStream;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.core.io.FileSystemResource;
import org.springframework.core.io.Resource;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Component;
import org.springframework.web.multipart.MultipartFile;
import org.springframework.web.server.ResponseStatusException;

/** 게시글 이미지를 app.uploads.dir 폴더에 무작위 이름으로 저장한다. DB에는 파일명·형식만 둔다. */
@Component
public class ImageStore {
    public static final long MAX_BYTES = 5L * 1024 * 1024;
    private static final long MAX_PIXELS = 40_000_000L;
    private static final long DECODE_PIXELS = 1_000_000L;
    private static final Map<String, String> TYPES =
            Map.of(
                    "jpg",
                    "image/jpeg",
                    "png",
                    "image/png",
                    "webp",
                    "image/webp",
                    "gif",
                    "image/gif");

    // save()가 만드는 이름(UUID.확장자)만 받는다. 경로 조작(../)을 막는다.
    private static final Pattern NAME =
            Pattern.compile(
                    "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}[.](jpg|png|webp|gif)");

    private final Path dir;

    public ImageStore(@Value("${app.uploads.dir:./uploads}") String dir) {
        this.dir = Path.of(dir).toAbsolutePath().normalize();
        try {
            Files.createDirectories(this.dir);
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }

    /** 디코딩한 형식으로 이름과 응답 타입을 정하고 원본 파일을 저장한다. */
    public StoredImage save(MultipartFile file) {
        if (file.getSize() > MAX_BYTES) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "이미지는 5MB 이하만 올릴 수 있습니다.");
        }
        try {
            byte[] bytes = file.getBytes();
            String extension = decodedExtension(bytes).orElseThrow(ImageStore::invalidImage);
            // 촬영 위치(GPS) 등 메타데이터는 공개 전에 지운다. 지운 결과가 깨졌으면(드문 구조) 원본을 쓴다.
            byte[] stripped = ImageMetadata.strip(bytes, extension);
            if (stripped != bytes && decodedExtension(stripped).isPresent()) {
                bytes = stripped;
            }
            String name = UUID.randomUUID() + "." + extension;
            Files.write(dir.resolve(name), bytes);
            return new StoredImage(name, TYPES.get(extension));
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }

    private static Optional<String> decodedExtension(byte[] bytes) {
        try (var input = new MemoryCacheImageInputStream(new ByteArrayInputStream(bytes))) {
            var readers = ImageIO.getImageReaders(input);
            if (!readers.hasNext()) {
                return Optional.empty();
            }
            ImageReader reader = readers.next();
            try {
                String extension = extensionOf(reader);
                if (!TYPES.containsKey(extension)) {
                    return Optional.empty();
                }
                reader.setInput(input);
                if ((long) reader.getWidth(0) * reader.getHeight(0) > MAX_PIXELS) {
                    throw new ResponseStatusException(
                            HttpStatus.BAD_REQUEST, "이미지는 4천만 픽셀 이하만 올릴 수 있습니다.");
                }
                AtomicBoolean warned = new AtomicBoolean();
                reader.addIIOReadWarningListener((source, warning) -> warned.set(true));
                // 끝까지 디코딩해 깨진 파일을 거르되, 큰 이미지는 건너뛰며 읽어(subsampling) 메모리에 올리는 픽셀을
                // 약 100만 개로 줄인다. 4천만 픽셀을 그대로 풀면 한 장에 160 MB 넘게 써서 동시 업로드에 서버가 멈출 수 있다.
                ImageReadParam param = reader.getDefaultReadParam();
                int step = subsamplingStep((long) reader.getWidth(0) * reader.getHeight(0));
                if (step > 1) {
                    param.setSourceSubsampling(step, step, 0, 0);
                }
                return reader.read(0, param) != null && !warned.get()
                        ? Optional.of(extension)
                        : Optional.empty();
            } finally {
                reader.dispose();
            }
        } catch (ResponseStatusException e) {
            throw e;
        } catch (IOException | RuntimeException e) {
            return Optional.empty();
        }
    }

    private static int subsamplingStep(long pixels) {
        return (int) Math.max(1, Math.ceil(Math.sqrt(pixels / (double) DECODE_PIXELS)));
    }

    private static String extensionOf(ImageReader reader) throws IOException {
        String format = reader.getFormatName().toLowerCase(Locale.ROOT);
        return format.equals("jpeg") ? "jpg" : format;
    }

    private static ResponseStatusException invalidImage() {
        return new ResponseStatusException(
                HttpStatus.BAD_REQUEST, "정상적인 JPG, PNG, WEBP, GIF 이미지만 올릴 수 있습니다.");
    }

    public Resource open(String name) {
        return new FileSystemResource(dir.resolve(name));
    }

    /** 예전에 파일명이나 요청 MIME만 믿고 저장한 파일도 실제 이미지 헤더로 확인한다. */
    public Optional<String> typeOf(String name) {
        if (!NAME.matcher(name).matches()) {
            return Optional.empty();
        }
        Path path = dir.resolve(name);
        if (!Files.isRegularFile(path)) {
            return Optional.empty();
        }
        try (var file = Files.newInputStream(path);
                var input = new MemoryCacheImageInputStream(file)) {
            var readers = ImageIO.getImageReaders(input);
            if (!readers.hasNext()) {
                return Optional.empty();
            }
            ImageReader reader = readers.next();
            try {
                return Optional.ofNullable(TYPES.get(extensionOf(reader)));
            } finally {
                reader.dispose();
            }
        } catch (IOException e) {
            return Optional.empty();
        }
    }

    /** 파일이 이미 없어도 넘어간다. */
    public void delete(String name) {
        try {
            Files.deleteIfExists(dir.resolve(name));
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
    }
}
