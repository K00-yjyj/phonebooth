package com.ssafy.backend.site;

import java.time.OffsetDateTime;

public record NoticeDetail(
        long id, String type, String title, String content, OffsetDateTime publishedAt) {}
