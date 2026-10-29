package com.ssafy.backend.site;

import java.util.List;

public record HomeSummary(List<NoticeSummary> notices, List<RankingEntry> rankings) {}
