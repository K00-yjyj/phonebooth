package com.ssafy.backend.board;

import java.io.IOException;
import java.io.InputStream;
import java.io.UncheckedIOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardCopyOption;
import java.util.Map;
import java.util.Optional;
import java.util.UUID;
import java.util.regex.Pattern;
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
    private static final Map<String, String> EXTENSIONS =
            Map.of(
                    "image/jpeg",
                    "jpg",
                    "image/png",
                    "png",
                    "image/webp",
                    "webp",
                    "image/gif",
                    "gif");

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

    /**
     * 저장한 파일명을 돌려준다. 형식은 업로드가 주장하는 Content-Type이 아니라 파일 앞 바이트(매직 바이트)로 정한다. 이미지가 아니거나 5MB를 넘으면 400.
     */
    public String save(MultipartFile file) {
        String type = file.isEmpty() ? null : sniffType(file);
        String extension = type == null ? null : EXTENSIONS.get(type);
        if (extension == null) {
            throw new ResponseStatusException(
                    HttpStatus.BAD_REQUEST, "JPG, PNG, WEBP, GIF 이미지만 올릴 수 있습니다.");
        }
        if (file.getSize() > MAX_BYTES) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "이미지는 5MB 이하만 올릴 수 있습니다.");
        }
        String name = UUID.randomUUID() + "." + extension;
        try {
            Files.copy(
                    file.getInputStream(), dir.resolve(name), StandardCopyOption.REPLACE_EXISTING);
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
        return name;
    }

    // 프론트 lib/imageType.ts와 같은 기준이다.
    private static String sniffType(MultipartFile file) {
        byte[] head;
        try (InputStream in = file.getInputStream()) {
            head = in.readNBytes(12);
        } catch (IOException e) {
            throw new UncheckedIOException(e);
        }
        if (startsWith(head, 0, 0xFF, 0xD8, 0xFF)) {
            return "image/jpeg";
        }
        if (startsWith(head, 0, 0x89, 'P', 'N', 'G', 0x0D, 0x0A, 0x1A, 0x0A)) {
            return "image/png";
        }
        if (startsWith(head, 0, 'G', 'I', 'F', '8')
                && (startsWith(head, 4, '7', 'a') || startsWith(head, 4, '9', 'a'))) {
            return "image/gif";
        }
        // RIFF....WEBP, 가운데 4바이트는 파일 크기.
        if (startsWith(head, 0, 'R', 'I', 'F', 'F') && startsWith(head, 8, 'W', 'E', 'B', 'P')) {
            return "image/webp";
        }
        return null;
    }

    private static boolean startsWith(byte[] data, int offset, int... expected) {
        if (data.length < offset + expected.length) {
            return false;
        }
        for (int i = 0; i < expected.length; i++) {
            if ((data[offset + i] & 0xFF) != expected[i]) {
                return false;
            }
        }
        return true;
    }

    public Resource open(String name) {
        return new FileSystemResource(dir.resolve(name));
    }

    /** 본문 이미지처럼 DB에 형식이 없는 파일. 이름이 올바르고 파일이 있으면 형식을 돌려준다. */
    public Optional<String> typeOf(String name) {
        if (!NAME.matcher(name).matches() || !Files.isRegularFile(dir.resolve(name))) {
            return Optional.empty();
        }
        String extension = name.substring(name.lastIndexOf('.') + 1);
        return EXTENSIONS.entrySet().stream()
                .filter(entry -> entry.getValue().equals(extension))
                .map(Map.Entry::getKey)
                .findFirst();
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
