package com.ssafy.backend.board;

import java.time.OffsetDateTime;

public record Comment(
        long id,
        String content,
        String authorId,
        String authorNickname,
        long likeCount,
        boolean liked,
        OffsetDateTime createdAt) {}
