package com.ssafy.backend.site;

import java.time.OffsetDateTime;

public record NoticeSummary(long id, String type, String title, OffsetDateTime publishedAt) {}
