package com.ssafy.backend.game;

import com.ssafy.backend.game.PlayerProfileRepository.PlayerProfile;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.server.ResponseStatusException;

// 사이트 개인 전적. 랭킹·전적에서 닉네임을 누르면 연다.
@RestController
public class PlayerController {
    private final PlayerProfileRepository repository;

    public PlayerController(PlayerProfileRepository repository) {
        this.repository = repository;
    }

    @GetMapping("/players/{playerId}")
    public PlayerProfile player(@PathVariable String playerId) {
        return repository
                .profile(playerId)
                .orElseThrow(
                        () ->
                                new ResponseStatusException(
                                        HttpStatus.NOT_FOUND, "플레이어 기록을 찾을 수 없습니다."));
    }
}
