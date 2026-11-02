package com.ssafy.backend.game;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RestController;

// 게임 exe가 시작할 때 확인한다. 응답이 없거나 open이 false면 게임이 시작화면을 막는다.
// 베타를 닫을 때는 서버 .env의 GAME_OPEN=false로 바꾸고 backend만 다시 띄운다. 사이트는 그대로다.
@RestController
public class GameController {
    private final boolean open;
    private final GameResultService results;

    public GameController(@Value("${app.game.open:true}") boolean open, GameResultService results) {
        this.open = open;
        this.results = results;
    }

    @GetMapping("/game/status")
    public GameStatus status() {
        return new GameStatus(open);
    }

    // 결과 화면이 뜰 때 각 플레이어가 자기 결과를 보낸다. 처음이면 201, 이미 반영한 판이면 200.
    // 게임 키가 틀리면 403, 말이 안 되는 결과면 400, 같은 플레이어가 너무 자주 보내면 429.
    @PostMapping("/game/results")
    public ResponseEntity<Void> result(
            @RequestHeader(value = "X-Game-Key", required = false) String key,
            @RequestHeader(value = "Authorization", required = false) String authorization,
            @RequestBody GameResultRequest request) {
        return ResponseEntity.status(
                        results.record(request, key, authorization)
                                ? HttpStatus.CREATED
                                : HttpStatus.OK)
                .build();
    }

    public record GameStatus(boolean open) {}
}
