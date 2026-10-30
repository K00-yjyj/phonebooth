package com.ssafy.backend.board;

/** 글 하나의 좋아요 수와 요청한 사용자의 좋아요 여부. */
public record LikeStatus(long likeCount, boolean liked) {}
