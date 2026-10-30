package com.ssafy.backend.board;

import java.time.OffsetDateTime;

/** imageUrl은 백엔드 기준 경로(/board/posts/{id}/image?v=파일명)이며 이미지가 없으면 null. */
public record PostSummary(
        long id,
        String category,
        String title,
        String content,
        String authorId,
        String authorNickname,
        String imageUrl,
        long commentCount,
        long likeCount,
        boolean liked,
        OffsetDateTime createdAt) {}
