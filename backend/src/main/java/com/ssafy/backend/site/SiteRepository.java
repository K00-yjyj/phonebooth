package com.ssafy.backend.site;

import java.sql.PreparedStatement;
import java.time.OffsetDateTime;
import java.util.Map;
import java.util.Optional;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.support.GeneratedKeyHolder;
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

    // 랭킹 표 정렬 기준(S15P31E107-468). 키는 API의 sort 값, 값은 SELECT 결과를 기준으로 한 ORDER BY 식이다.
    // 순위(position)는 정렬과 상관없이 최고 단계·탈출 횟수로 매긴다.
    private static final Map<String, String> RANKING_SORTS =
            Map.of(
                    "rank", "position",
                    "bestStage", "ps.best_stage",
                    "escapes", "ps.escapes",
                    "escapeRate",
                            "CASE WHEN ps.matches > 0 THEN ps.escapes * 1.0 / ps.matches ELSE 0 END",
                    "deaths", "COALESCE(gr.deaths, 0)",
                    "matches", "ps.matches",
                    "seconds", "COALESCE(gr.seconds, 0)");

    public static boolean isRankingSort(String sort) {
        return RANKING_SORTS.containsKey(sort);
    }

    public PageResponse<RankingEntry> rankings(int page, int size) {
        return rankings(page, size, "rank", true);
    }

    // ascending이 거짓이면 내림차순. 같은 값끼리는 랭킹 순서(최고 단계·탈출·플레이어 ID)로 고정한다.
    public PageResponse<RankingEntry> rankings(int page, int size, String sort, boolean ascending) {
        String expression = RANKING_SORTS.get(sort);
        if (expression == null) {
            throw new IllegalArgumentException("unknown ranking sort: " + sort);
        }
        String direction = ascending ? "ASC" : "DESC";
        long count =
                jdbc.queryForObject(
                        "SELECT COUNT(*) FROM player_stats WHERE matches > 0 AND user_id IS NOT NULL",
                        Long.class);
        var items =
                jdbc.query(
                        "SELECT RANK() OVER (ORDER BY ps.best_stage DESC, ps.escapes DESC) AS position,"
                                + " ps.player_id, ps.nickname, ps.best_stage, ps.escapes, ps.matches,"
                                + " COALESCE(gr.deaths, 0) AS deaths, COALESCE(gr.seconds, 0) AS seconds"
                                + " FROM player_stats ps LEFT JOIN (SELECT player_id,"
                                + " SUM(CASE WHEN outcome = 'dead' THEN 1 ELSE 0 END) AS deaths,"
                                + " SUM(COALESCE(seconds, 0)) AS seconds FROM game_results"
                                + " GROUP BY player_id) gr ON gr.player_id = ps.player_id"
                                + " WHERE ps.matches > 0 AND ps.user_id IS NOT NULL"
                                + " ORDER BY "
                                + expression
                                + " "
                                + direction
                                + ", ps.best_stage DESC, ps.escapes DESC, ps.player_id"
                                + " LIMIT ? OFFSET ?",
                        (row, index) ->
                                new RankingEntry(
                                        row.getLong("position"),
                                        row.getString("player_id"),
                                        row.getString("nickname"),
                                        row.getInt("best_stage"),
                                        row.getInt("escapes"),
                                        row.getInt("matches"),
                                        row.getInt("deaths"),
                                        row.getLong("seconds")),
                        size,
                        (long) page * size);
        return PageResponse.of(items, page, size, count);
    }

    @Transactional
    public long createNotice(String type, String title, String content) {
        var keys = new GeneratedKeyHolder();
        jdbc.update(
                connection -> {
                    PreparedStatement statement =
                            connection.prepareStatement(
                                    "INSERT INTO site_notices (type, title, content) VALUES (?, ?, ?)",
                                    new String[] {"id"});
                    statement.setString(1, type);
                    statement.setString(2, title);
                    statement.setString(3, content);
                    return statement;
                },
                keys);
        return keys.getKey().longValue();
    }

    @Transactional
    public boolean updateNotice(long id, String type, String title, String content) {
        return jdbc.update(
                        "UPDATE site_notices SET type = ?, title = ?, content = ? WHERE id = ?",
                        type,
                        title,
                        content,
                        id)
                > 0;
    }

    @Transactional
    public boolean deleteNotice(long id) {
        return jdbc.update("DELETE FROM site_notices WHERE id = ?", id) > 0;
    }

    public HomeSummary home() {
        return new HomeSummary(notices(null, 0, 5).items(), rankings(0, 5).items());
    }
}
