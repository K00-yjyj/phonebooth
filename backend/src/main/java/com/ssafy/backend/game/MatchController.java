package com.ssafy.backend.game;

import com.ssafy.backend.game.MatchHistoryRepository.MatchDetail;
import com.ssafy.backend.game.MatchHistoryRepository.MatchSummary;
import com.ssafy.backend.site.PageResponse;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.server.ResponseStatusException;

// 사이트 전적 화면. 최근 판부터 목록을 주고, 판을 누르면 팀원 전원의 결과를 준다.
@RestController
public class MatchController {
    private final MatchHistoryRepository repository;

    public MatchController(MatchHistoryRepository repository) {
        this.repository = repository;
    }

    @GetMapping("/matches")
    public PageResponse<MatchSummary> matches(
            @RequestParam(defaultValue = "0") int page,
            @RequestParam(defaultValue = "20") int size) {
        if (page < 0 || size < 1 || size > 50) {
            throw new ResponseStatusException(
                    HttpStatus.BAD_REQUEST, "페이지는 0 이상, 목록 크기는 1~50이어야 합니다.");
        }
        return repository.matches(page, size);
    }

    @GetMapping("/matches/{matchId}")
    public MatchDetail match(@PathVariable String matchId) {
        return repository
                .match(matchId)
                .orElseThrow(
                        () ->
                                new ResponseStatusException(
                                        HttpStatus.NOT_FOUND, "판 기록을 찾을 수 없습니다."));
    }
}
