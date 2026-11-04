package com.ssafy.backend.game;

import java.util.List;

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
        Integer callSeconds,
        // 칭호·부활·추격 기록(S15P31E107-462). titles는 그 판에서 받은 칭호 종류 이름(RoundTitleKind)이다.
        Integer mimicked,
        Integer chased,
        Boolean diedInCall,
        Integer revived,
        Integer revives,
        Integer deaths,
        List<String> titles) {}
