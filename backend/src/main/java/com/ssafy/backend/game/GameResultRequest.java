package com.ssafy.backend.game;

// escaped 뒤의 값은 선택이다. 랭킹 산정 방식을 바꿀 때 다시 계산하려고 원본(game_results)에만 남긴다.
public record GameResultRequest(
        String matchId,
        String playerId,
        String nickname,
        Boolean escaped,
        String outcome,
        Integer players,
        Integer difficulty,
        Integer seconds,
        Integer missionsCompleted,
        Integer missionsTarget,
        String version,
        Boolean host,
        String runId,
        Integer missionsDone,
        Integer hits,
        Integer survivalSeconds,
        Integer distance,
        Integer callSeconds) {}
