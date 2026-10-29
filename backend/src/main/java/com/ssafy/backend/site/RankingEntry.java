package com.ssafy.backend.site;

public record RankingEntry(long rank, String playerId, String nickname, int escapes, int matches) {}
