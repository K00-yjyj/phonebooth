package com.ssafy.backend.game;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

// 게임 exe가 시작할 때 확인한다. 응답이 없거나 open이 false면 게임이 시작화면을 막는다.
// 베타를 닫을 때는 서버 .env의 GAME_OPEN=false로 바꾸고 backend만 다시 띄운다. 사이트는 그대로다.
@RestController
public class GameController {
    private final boolean open;

    public GameController(@Value("${app.game.open:true}") boolean open) {
        this.open = open;
    }

    @GetMapping("/game/status")
    public GameStatus status() {
        return new GameStatus(open);
    }

    public record GameStatus(boolean open) {}
}
