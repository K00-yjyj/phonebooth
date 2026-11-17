package com.ssafy.backend.telemetry;

import jakarta.servlet.http.HttpServletRequest;
import java.io.IOException;
import java.io.InputStream;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.server.ResponseStatusException;
import tools.jackson.core.JacksonException;
import tools.jackson.databind.ObjectMapper;

// 게임 호스트가 판이 끝난 뒤 올리는 매치 로그(gzip JSON Lines). 괴물 AI 학습·분석용이다.
// 로그인 없이 받으므로 크기·형식·남은 디스크로만 막는다. 본문은 한도까지만 읽어 큰 요청이 메모리를 채우지 못하게 한다.
@RestController
public class TelemetryController {
    private final MatchLogStore store;
    private final ErrorReportStore errors;
    private final ObjectMapper json;

    public TelemetryController(MatchLogStore store, ErrorReportStore errors, ObjectMapper json) {
        this.store = store;
        this.errors = errors;
        this.json = json;
    }

    @PostMapping("/telemetry/matches")
    @ResponseStatus(HttpStatus.CREATED)
    public void upload(HttpServletRequest request) throws IOException {
        byte[] body = readUpTo(request, store.maxBytes(), "매치 로그가 너무 큽니다.");
        store.save(body);
    }

    // 게임이 접속 실패·예외를 만날 때 보내는 보고(JSON 한 건). 매치 로그처럼 한도까지만 읽는다.
    @PostMapping("/telemetry/errors")
    @ResponseStatus(HttpStatus.CREATED)
    public void report(HttpServletRequest request) throws IOException {
        byte[] body = readUpTo(request, errors.maxBytes(), "오류 보고가 너무 큽니다.");
        ErrorReportRequest report;
        try {
            report = json.readValue(body, ErrorReportRequest.class);
        } catch (JacksonException notJson) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "오류 보고 형식이 아닙니다.");
        }
        // 본문이 JSON null이면 readValue가 null을 돌려준다.
        if (report == null) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "오류 보고 형식이 아닙니다.");
        }
        errors.append(report);
    }

    private static byte[] readUpTo(HttpServletRequest request, long limit, String tooLargeMessage)
            throws IOException {
        if (request.getContentLengthLong() > limit) {
            throw new ResponseStatusException(HttpStatus.CONTENT_TOO_LARGE, tooLargeMessage);
        }

        try (InputStream input = request.getInputStream()) {
            byte[] body = input.readNBytes((int) limit + 1);
            if (body.length > limit) {
                throw new ResponseStatusException(HttpStatus.CONTENT_TOO_LARGE, tooLargeMessage);
            }
            return body;
        }
    }
}
