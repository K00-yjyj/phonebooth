package com.ssafy.backend.telemetry;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.StandardOpenOption;
import java.time.Instant;
import java.time.LocalDate;
import java.time.ZoneOffset;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Component;
import org.springframework.web.server.ResponseStatusException;
import tools.jackson.databind.ObjectMapper;

// 게임이 보내는 접속 실패·예외 보고. 매치 로그처럼 DB 대신 파일에 두고, 하루 한 파일(JSON Lines)에 덧붙인다.
// 로그인 없이 받으므로 필드 길이·하루 파일 크기로만 막는다. 플레이어 ID·닉네임·IP는 받지도 적지도 않는다.
@Component
public class ErrorReportStore {
    static final int MAX_SHORT = 64;
    static final int MAX_MESSAGE = 2000;
    static final int MAX_STACK = 8000;

    private final Path directory;
    private final long maxBytes;
    private final long maxDayBytes;
    private final ObjectMapper json;

    public ErrorReportStore(
            @Value("${app.telemetry.dir:./data/telemetry}") Path directory,
            @Value("${app.telemetry.errors-max-bytes:65536}") long maxBytes,
            @Value("${app.telemetry.errors-max-day-bytes:52428800}") long maxDayBytes,
            ObjectMapper json) {
        this.directory = directory.resolve("errors");
        this.maxBytes = maxBytes;
        this.maxDayBytes = maxDayBytes;
        this.json = json;
    }

    public long maxBytes() {
        return maxBytes;
    }

    // 여러 요청이 같은 파일에 쓰므로 줄이 섞이지 않게 한 번에 하나만 덧붙인다.
    public synchronized void append(ErrorReportRequest report) throws IOException {
        validate(report);
        Files.createDirectories(directory);
        Path day = directory.resolve(LocalDate.now(ZoneOffset.UTC) + ".jsonl");
        if (Files.exists(day) && Files.size(day) >= maxDayBytes) {
            throw new ResponseStatusException(HttpStatus.TOO_MANY_REQUESTS, "오늘 오류 보고 한도를 넘었습니다.");
        }

        // Jackson이 줄바꿈을 \n으로 이스케이프하므로 한 보고가 한 줄이다. 받은 시각은 서버가 붙인다.
        String line = json.writeValueAsString(new StoredReport(Instant.now(), report)) + "\n";
        Files.writeString(
                day,
                line,
                StandardCharsets.UTF_8,
                StandardOpenOption.CREATE,
                StandardOpenOption.APPEND);
    }

    private static void validate(ErrorReportRequest report) {
        requireLength("kind", report.kind(), 1, MAX_SHORT);
        requireLength("message", report.message(), 1, MAX_MESSAGE);
        requireLength("stack", report.stack(), 0, MAX_STACK);
        requireLength("version", report.version(), 0, MAX_SHORT);
        requireLength("os", report.os(), 0, 200);
        requireLength("scene", report.scene(), 0, MAX_SHORT);
        requireLength("role", report.role(), 0, MAX_SHORT);
        requireLength("runId", report.runId(), 0, MAX_SHORT);
        requireLength("launchId", report.launchId(), 0, MAX_SHORT);
        requireLength("breadcrumbs", report.breadcrumbs(), 0, MAX_STACK);
        requireLength("protocol", report.protocol(), 0, 16);
        requireLength("region", report.region(), 0, MAX_SHORT);
        requireRange("uptime", report.uptime(), 1_000_000);
        requireRange("seconds", report.seconds(), 1_000_000);
        requireRange("rtt", report.rtt(), 600_000);
    }

    private static void requireRange(String name, Integer value, int max) {
        if (value != null && (value < 0 || value > max)) {
            throw badRequest(name);
        }
    }

    private static void requireLength(String name, String value, int min, int max) {
        int length = value == null ? 0 : value.length();
        if (length < min || length > max) {
            throw badRequest(name);
        }
    }

    private static ResponseStatusException badRequest(String field) {
        return new ResponseStatusException(HttpStatus.BAD_REQUEST, field + " 값이 잘못되었습니다.");
    }

    record StoredReport(Instant receivedAt, ErrorReportRequest report) {}
}
