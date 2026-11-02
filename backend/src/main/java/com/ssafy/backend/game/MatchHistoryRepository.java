package com.ssafy.backend.game;

import com.ssafy.backend.site.PageResponse;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Optional;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Repository;
import org.springframework.transaction.annotation.Transactional;

// 판 단위 전적. game_results에 플레이어마다 따로 들어온 결과를 판 ID로 묶는다.
// 각 PC가 자기 결과만 보내므로 결과 화면 전에 나간 사람은 그 판에서 빠진다.
@Repository
@Transactional(readOnly = true)
public class MatchHistoryRepository {
    private final JdbcTemplate jdbc;

    public MatchHistoryRepository(JdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    public PageResponse<MatchSummary> matches(int page, int size) {
        long count =
                jdbc.queryForObject(
                        "SELECT COUNT(DISTINCT match_id) FROM game_results", Long.class);
        List<String> ids =
                jdbc.query(
                        "SELECT match_id, MIN(created_at) AS played_at FROM game_results"
                                + " GROUP BY match_id ORDER BY played_at DESC, match_id"
                                + " LIMIT ? OFFSET ?",
                        (row, index) -> row.getString("match_id"),
                        size,
                        (long) page * size);
        Map<String, List<Row>> rows = rows(ids);
        List<MatchSummary> items = new ArrayList<>();
        for (String id : ids) {
            items.add(summarize(id, rows.get(id)));
        }
        return PageResponse.of(items, page, size, count);
    }

    public Optional<MatchDetail> match(String matchId) {
        List<Row> rows = rows(List.of(matchId)).get(matchId);
        if (rows == null) {
            return Optional.empty();
        }

        MatchSummary summary = summarize(matchId, rows);
        List<MatchPlayer> members = new ArrayList<>();
        Row host = representative(rows);
        members.add(host.toPlayer(true));
        for (Row row : rows) {
            if (row != host) {
                members.add(row.toPlayer(false));
            }
        }
        return Optional.of(new MatchDetail(summary, members));
    }

    private Map<String, List<Row>> rows(List<String> ids) {
        Map<String, List<Row>> byMatch = new LinkedHashMap<>();
        if (ids.isEmpty()) {
            return byMatch;
        }

        String marks = String.join(", ", Collections.nCopies(ids.size(), "?"));
        jdbc.query(
                "SELECT gr.match_id, gr.created_at, COALESCE(gr.nickname, ps.nickname) AS nickname,"
                        + " gr.host, gr.escaped, gr.outcome, gr.players, gr.difficulty, gr.seconds,"
                        + " gr.missions_completed, gr.missions_target, gr.game_version"
                        + " FROM game_results gr LEFT JOIN player_stats ps"
                        + " ON ps.player_id = gr.player_id"
                        + " WHERE gr.match_id IN ("
                        + marks
                        + ") ORDER BY gr.created_at, gr.player_id",
                (row) -> {
                    byMatch.computeIfAbsent(row.getString("match_id"), key -> new ArrayList<>())
                            .add(
                                    new Row(
                                            row.getObject("created_at", OffsetDateTime.class),
                                            row.getString("nickname"),
                                            (Boolean) row.getObject("host"),
                                            row.getBoolean("escaped"),
                                            row.getString("outcome"),
                                            (Integer) row.getObject("players"),
                                            (Integer) row.getObject("difficulty"),
                                            (Integer) row.getObject("seconds"),
                                            (Integer) row.getObject("missions_completed"),
                                            (Integer) row.getObject("missions_target"),
                                            row.getString("game_version")));
                },
                ids.toArray());
        return byMatch;
    }

    // 판 정보는 같은 판 결과들 중 값이 있는 것을 쓴다. 인원은 게임이 알린 수, 없으면 결과를 보낸 사람 수.
    private static MatchSummary summarize(String matchId, List<Row> rows) {
        Row first = rows.get(0);
        int escaped = 0;
        Integer players = null;
        Integer difficulty = null;
        Integer seconds = null;
        Integer missionsCompleted = null;
        Integer missionsTarget = null;
        String version = null;
        for (Row row : rows) {
            escaped += row.escaped() ? 1 : 0;
            players = max(players, row.players());
            difficulty = max(difficulty, row.difficulty());
            seconds = max(seconds, row.seconds());
            missionsCompleted = max(missionsCompleted, row.missionsCompleted());
            missionsTarget = max(missionsTarget, row.missionsTarget());
            version = version != null ? version : row.version();
        }

        return new MatchSummary(
                matchId,
                first.createdAt(),
                representative(rows).nickname(),
                players != null ? Math.max(players, rows.size()) : rows.size(),
                rows.size(),
                escaped,
                escaped > 0,
                difficulty,
                seconds,
                missionsCompleted,
                missionsTarget,
                version);
    }

    // 방장이 보낸 결과. 1.0.6처럼 방장 표시가 없는 기록은 가장 먼저 보낸 사람을 대표로 쓴다.
    private static Row representative(List<Row> rows) {
        for (Row row : rows) {
            if (Boolean.TRUE.equals(row.host())) {
                return row;
            }
        }
        return rows.get(0);
    }

    private static Integer max(Integer current, Integer value) {
        if (value == null) {
            return current;
        }
        return current == null ? value : Math.max(current, value);
    }

    private record Row(
            OffsetDateTime createdAt,
            String nickname,
            Boolean host,
            boolean escaped,
            String outcome,
            Integer players,
            Integer difficulty,
            Integer seconds,
            Integer missionsCompleted,
            Integer missionsTarget,
            String version) {

        MatchPlayer toPlayer(boolean representative) {
            String result = outcome != null ? outcome : escaped ? "escaped" : "dead";
            return new MatchPlayer(nickname, result, escaped, representative);
        }
    }

    public record MatchSummary(
            String matchId,
            OffsetDateTime playedAt,
            String hostNickname,
            int players,
            int reported,
            int escaped,
            boolean success,
            Integer difficulty,
            Integer seconds,
            Integer missionsCompleted,
            Integer missionsTarget,
            String version) {}

    // host는 목록에서 대표로 보인 사람(방장, 표시가 없으면 가장 먼저 보낸 사람)이다.
    public record MatchPlayer(String nickname, String outcome, boolean escaped, boolean host) {}

    public record MatchDetail(MatchSummary match, List<MatchPlayer> members) {}
}
