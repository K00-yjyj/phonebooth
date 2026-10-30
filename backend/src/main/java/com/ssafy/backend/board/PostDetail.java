package com.ssafy.backend.board;

import java.time.OffsetDateTime;
import java.util.List;

public record PostDetail(
        long id,
        String category,
        String title,
        String content,
        String authorId,
        String authorNickname,
        String imageUrl,
        OffsetDateTime createdAt,
        OffsetDateTime updatedAt,
        long likeCount,
        boolean liked,
        List<Comment> comments) {}
