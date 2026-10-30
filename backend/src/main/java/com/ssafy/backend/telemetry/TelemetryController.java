package com.ssafy.backend.telemetry;

import jakarta.servlet.http.HttpServletRequest;
import java.io.IOException;
import java.io.InputStream;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.server.ResponseStatusException;

// 게임 호스트가 판이 끝난 뒤 올리는 매치 로그(gzip JSON Lines). 괴물 AI 학습·분석용이다.
// 로그인 없이 받으므로 크기·형식·남은 디스크로만 막는다. 본문은 한도까지만 읽어 큰 요청이 메모리를 채우지 못하게 한다.
@RestController
public class TelemetryController {
    private final MatchLogStore store;

    public TelemetryController(MatchLogStore store) {
        this.store = store;
    }

    @PostMapping("/telemetry/matches")
    @ResponseStatus(HttpStatus.CREATED)
    public void upload(HttpServletRequest request) throws IOException {
        long limit = store.maxBytes();
        if (request.getContentLengthLong() > limit) {
            throw tooLarge();
        }

        try (InputStream input = request.getInputStream()) {
            byte[] body = input.readNBytes((int) limit + 1);
            if (body.length > limit) {
                throw tooLarge();
            }
            store.save(body);
        }
    }

    private static ResponseStatusException tooLarge() {
        return new ResponseStatusException(HttpStatus.CONTENT_TOO_LARGE, "매치 로그가 너무 큽니다.");
    }
}
