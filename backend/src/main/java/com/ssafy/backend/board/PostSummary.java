package com.ssafy.backend.board;

import java.time.OffsetDateTime;

public record PostSummary(
        long id,
        String title,
        String authorNickname,
        long commentCount,
        OffsetDateTime createdAt) {}
