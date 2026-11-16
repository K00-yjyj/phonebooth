package com.ssafy.backend.telemetry;

import java.io.BufferedReader;
import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardCopyOption;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.util.UUID;
import java.util.stream.Stream;
import java.util.zip.GZIPInputStream;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Component;
import org.springframework.web.server.ResponseStatusException;

// 매치 로그를 DB가 아닌 파일로 둔다. 위치 샘플이 판마다 수천 줄이라 행으로 넣으면 DB가 무거워지고,
// 학습 쪽은 어차피 파일 묶음으로 내려받아 쓴다. 배포에서는 compose가 이 폴더를 서버 telemetry/에 연결한다.
@Component
public class MatchLogStore {
    // 첫 줄이 판 정보여야 한다. 압축은 앞부분만 풀어 확인하므로 압축 폭탄도 끝까지 풀지 않는다.
    private static final String MATCH_HEADER_PREFIX = "{\"type\":\"match\"";

    private final Path directory;
    private final long maxBytes;
    private final long minFreeBytes;
    private final long maxDayBytes;

    public MatchLogStore(
            @Value("${app.telemetry.dir:./data/telemetry}") Path directory,
            @Value("${app.telemetry.max-bytes:1048576}") long maxBytes,
            @Value("${app.telemetry.min-free-bytes:1073741824}") long minFreeBytes,
            @Value("${app.telemetry.matches-max-day-bytes:524288000}") long maxDayBytes) {
        this.directory = directory;
        this.maxBytes = maxBytes;
        this.minFreeBytes = minFreeBytes;
        this.maxDayBytes = maxDayBytes;
    }

    public long maxBytes() {
        return maxBytes;
    }

    // 로그인 없이 받는 주소라 반복 업로드로 디스크를 채우지 못하게 하루(UTC) 받는 양에도 한도를 둔다.
    // 한도 확인과 쓰기 사이에 다른 요청이 끼지 않게 한 번에 하나씩 저장한다.
    public synchronized Path save(byte[] gzip) throws IOException {
        if (!startsWithMatchHeader(gzip)) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "매치 로그 형식이 아닙니다.");
        }

        Path day = directory.resolve(LocalDate.now(ZoneOffset.UTC).toString());
        Files.createDirectories(day);
        if (dayBytes(day) >= maxDayBytes) {
            throw new ResponseStatusException(
                    HttpStatus.TOO_MANY_REQUESTS, "오늘 받을 수 있는 매치 로그 양을 넘었습니다.");
        }
        if (Files.getFileStore(day).getUsableSpace() < minFreeBytes + gzip.length) {
            throw new ResponseStatusException(HttpStatus.INSUFFICIENT_STORAGE, "서버 저장 공간이 부족합니다.");
        }

        // 다 쓴 뒤 이름을 바꿔서, 내려받는 쪽이 쓰는 중인 파일을 집지 않게 한다.
        String name = System.currentTimeMillis() + "-" + UUID.randomUUID() + ".jsonl.gz";
        Path partial = day.resolve(name + ".part");
        Files.write(partial, gzip);
        return Files.move(partial, day.resolve(name), StandardCopyOption.ATOMIC_MOVE);
    }

    private static long dayBytes(Path day) throws IOException {
        try (Stream<Path> files = Files.list(day)) {
            long total = 0;
            for (Path file : (Iterable<Path>) files::iterator) {
                total += Files.size(file);
            }
            return total;
        }
    }

    private static boolean startsWithMatchHeader(byte[] gzip) {
        try (BufferedReader reader =
                new BufferedReader(
                        new InputStreamReader(
                                new GZIPInputStream(new ByteArrayInputStream(gzip)),
                                StandardCharsets.UTF_8))) {
            char[] head = new char[MATCH_HEADER_PREFIX.length()];
            int filled = 0;
            while (filled < head.length) {
                int read = reader.read(head, filled, head.length - filled);
                if (read < 0) {
                    return false;
                }
                filled += read;
            }
            return new String(head).equals(MATCH_HEADER_PREFIX);
        } catch (IOException notGzip) {
            return false;
        }
    }
}
