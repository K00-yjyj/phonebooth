package com.ssafy.backend.site;

// 최고 도달 단계가 높은 순, 같으면 탈출 횟수 순이다. 둘 다 같으면 같은 순위다.
public record RankingEntry(
        long rank, String playerId, String nickname, int bestStage, int escapes, int matches) {}
