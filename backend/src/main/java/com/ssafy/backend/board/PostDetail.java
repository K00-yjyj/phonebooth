package com.ssafy.backend.board;

import java.time.OffsetDateTime;
import java.util.List;

public record PostDetail(
        long id,
        String title,
        String content,
        String authorId,
        String authorNickname,
        OffsetDateTime createdAt,
        OffsetDateTime updatedAt,
        List<Comment> comments) {}
