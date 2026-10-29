package com.ssafy.backend.site;

import java.time.OffsetDateTime;
import java.util.Optional;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Repository;
import org.springframework.transaction.annotation.Transactional;

@Repository
@Transactional(readOnly = true)
public class SiteRepository {
    private final JdbcTemplate jdbc;

    public SiteRepository(JdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    public PageResponse<NoticeSummary> notices(String type, int page, int size) {
        String filter = " WHERE published_at <= CURRENT_TIMESTAMP";
        if (type != null) {
            filter += " AND type = ?";
        }
        Object[] filterArgs = type == null ? new Object[] {} : new Object[] {type};
        long count =
                jdbc.queryForObject(
                        "SELECT COUNT(*) FROM site_notices" + filter, Long.class, filterArgs);
        Object[] args =
                type == null
                        ? new Object[] {size, (long) page * size}
                        : new Object[] {type, size, (long) page * size};
        var items =
                jdbc.query(
                        "SELECT id, type, title, published_at FROM site_notices"
                                + filter
                                + " ORDER BY published_at DESC, id DESC LIMIT ? OFFSET ?",
                        (row, index) ->
                                new NoticeSummary(
                                        row.getLong("id"),
                                        row.getString("type"),
                                        row.getString("title"),
                                        row.getObject("published_at", OffsetDateTime.class)),
                        args);
        return PageResponse.of(items, page, size, count);
    }

    public Optional<NoticeDetail> notice(long id) {
        return jdbc
                .query(
                        "SELECT id, type, title, content, published_at FROM site_notices"
                                + " WHERE id = ? AND published_at <= CURRENT_TIMESTAMP",
                        (row, index) ->
                                new NoticeDetail(
                                        row.getLong("id"),
                                        row.getString("type"),
                                        row.getString("title"),
                                        row.getString("content"),
                                        row.getObject("published_at", OffsetDateTime.class)),
                        id)
                .stream()
                .findFirst();
    }

    public PageResponse<RankingEntry> rankings(int page, int size) {
        long count =
                jdbc.queryForObject(
                        "SELECT COUNT(*) FROM player_stats WHERE matches > 0", Long.class);
        var items =
                jdbc.query(
                        "SELECT RANK() OVER (ORDER BY escapes DESC) AS position, player_id, nickname, escapes, matches"
                                + " FROM player_stats WHERE matches > 0"
                                + " ORDER BY escapes DESC, player_id LIMIT ? OFFSET ?",
                        (row, index) ->
                                new RankingEntry(
                                        row.getLong("position"),
                                        row.getString("player_id"),
                                        row.getString("nickname"),
                                        row.getInt("escapes"),
                                        row.getInt("matches")),
                        size,
                        (long) page * size);
        return PageResponse.of(items, page, size, count);
    }

    public HomeSummary home() {
        return new HomeSummary(notices(null, 0, 5).items(), rankings(0, 5).items());
    }
}
