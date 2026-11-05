package com.ssafy.backend.game;

import com.ssafy.backend.site.PageResponse;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Optional;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Repository;
import org.springframework.transaction.annotation.Transactional;

// 게임 단위 전적. 한 게임은 성공해서 다음 단계로 이어진 판들이다(run_id). run_id가 없는 옛 기록은 판 하나가 한 게임이다.
// 각 PC가 자기 결과만 보내므로 결과 화면 전에 나간 사람은 그 판에서 빠진다.
@Repository
@Transactional(readOnly = true)
public class MatchHistoryRepository {
    private static final String GAME_ID = "COALESCE(run_id, match_id)";

    private final JdbcTemplate jdbc;

    public MatchHistoryRepository(JdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    public PageResponse<GameSummary> games(int page, int size) {
        long count =
                jdbc.queryForObject(
                        "SELECT COUNT(DISTINCT " + GAME_ID + ") FROM game_results", Long.class);
        List<String> ids =
                jdbc.query(
                        "SELECT "
                                + GAME_ID
                                + " AS game_id, MIN(created_at) AS played_at FROM game_results"
                                + " GROUP BY "
                                + GAME_ID
                                + " ORDER BY played_at DESC, game_id LIMIT ? OFFSET ?",
                        (row, index) -> row.getString("game_id"),
                        size,
                        (long) page * size);
        Map<String, List<Row>> rows = rows(ids);
        List<GameSummary> items = new ArrayList<>();
        for (String id : ids) {
            items.add(summarize(id, stages(rows.get(id))));
        }
        return PageResponse.of(items, page, size, count);
    }

    // 개인 전적의 최근 게임 목록처럼 게임 ID를 이미 알 때. 넘긴 순서를 지킨다.
    public List<GameSummary> summaries(List<String> gameIds) {
        Map<String, List<Row>> rows = rows(gameIds);
        List<GameSummary> items = new ArrayList<>();
        for (String id : gameIds) {
            if (rows.containsKey(id)) {
                items.add(summarize(id, stages(rows.get(id))));
            }
        }
        return items;
    }

    public Optional<GameDetail> game(String gameId) {
        List<Row> rows = rows(List.of(gameId)).get(gameId);
        if (rows == null) {
            return Optional.empty();
        }

        List<StageRecord> stages = stages(rows);
        return Optional.of(new GameDetail(summarize(gameId, stages), stages));
    }

    private Map<String, List<Row>> rows(List<String> ids) {
        Map<String, List<Row>> byGame = new LinkedHashMap<>();
        if (ids.isEmpty()) {
            return byGame;
        }

        String marks = String.join(", ", Collections.nCopies(ids.size(), "?"));
        jdbc.query(
                "SELECT COALESCE(gr.run_id, gr.match_id) AS game_id, gr.match_id, gr.player_id,"
                        + " gr.user_id, gr.created_at,"
                        + " COALESCE(gr.nickname, ps.nickname) AS nickname, gr.host, gr.escaped,"
                        + " gr.outcome, gr.players, ms.stage, gr.seconds,"
                        + " gr.missions_completed, gr.missions_target, gr.game_version,"
                        + " gr.missions_done, gr.hits, gr.survival_seconds, gr.distance_m,"
                        + " gr.call_seconds, gr.mimicked, gr.chased, gr.died_in_call,"
                        + " gr.revived, gr.revives, gr.deaths, gr.titles"
                        + " FROM game_results gr JOIN "
                        + MatchStages.SQL
                        + " ms ON ms.match_id = gr.match_id LEFT JOIN player_stats ps"
                        + " ON ps.player_id = gr.player_id"
                        + " WHERE COALESCE(gr.run_id, gr.match_id) IN ("
                        + marks
                        + ") ORDER BY gr.created_at, gr.player_id",
                (row) -> {
                    byGame.computeIfAbsent(row.getString("game_id"), key -> new ArrayList<>())
                            .add(
                                    new Row(
                                            row.getString("match_id"),
                                            row.getString("player_id"),
                                            row.getObject("user_id") != null,
                                            row.getObject("created_at", OffsetDateTime.class),
                                            row.getString("nickname"),
                                            (Boolean) row.getObject("host"),
                                            row.getBoolean("escaped"),
                                            row.getString("outcome"),
                                            (Integer) row.getObject("players"),
                                            (Integer) row.getObject("stage"),
                                            (Integer) row.getObject("seconds"),
                                            (Integer) row.getObject("missions_completed"),
                                            (Integer) row.getObject("missions_target"),
                                            row.getString("game_version"),
                                            new PlayerStats(
                                                    (Integer) row.getObject("missions_done"),
                                                    (Integer) row.getObject("hits"),
                                                    (Integer) row.getObject("survival_seconds"),
                                                    (Integer) row.getObject("distance_m"),
                                                    (Integer) row.getObject("call_seconds"),
                                                    (Integer) row.getObject("mimicked"),
                                                    (Integer) row.getObject("chased"),
                                                    (Boolean) row.getObject("died_in_call"),
                                                    (Integer) row.getObject("revived"),
                                                    (Integer) row.getObject("revives"),
                                                    (Integer) row.getObject("deaths"),
                                                    splitTitles(row.getString("titles")))));
                },
                ids.toArray());
        return byGame;
    }

    // 판(match_id)마다 한 단계. 단계 번호 순, 같으면 먼저 끝난 판 순이다.
    private static List<StageRecord> stages(List<Row> rows) {
        Map<String, List<Row>> byMatch = new LinkedHashMap<>();
        for (Row row : rows) {
            byMatch.computeIfAbsent(row.matchId(), key -> new ArrayList<>()).add(row);
        }

        List<StageRecord> stages = new ArrayList<>();
        for (List<Row> match : byMatch.values()) {
            stages.add(stage(match));
        }
        stages.sort(
                Comparator.comparing(
                                (StageRecord stage) ->
                                        stage.stage() != null ? stage.stage() : Integer.MAX_VALUE)
                        .thenComparing(StageRecord::playedAt));
        return stages;
    }

    private static StageRecord stage(List<Row> rows) {
        int escaped = 0;
        Integer players = null;
        Integer stage = null;
        Integer seconds = null;
        Integer missionsCompleted = null;
        Integer missionsTarget = null;
        for (Row row : rows) {
            escaped += row.escaped() ? 1 : 0;
            players = max(players, row.players());
            stage = max(stage, row.stage());
            seconds = max(seconds, row.seconds());
            missionsCompleted = max(missionsCompleted, row.missionsCompleted());
            missionsTarget = max(missionsTarget, row.missionsTarget());
        }

        Row host = representative(rows);
        List<MatchPlayer> members = new ArrayList<>();
        members.add(host.toPlayer(true));
        for (Row row : rows) {
            if (row != host) {
                members.add(row.toPlayer(false));
            }
        }

        return new StageRecord(
                rows.get(0).matchId(),
                stage,
                rows.get(0).createdAt(),
                players != null ? Math.max(players, rows.size()) : rows.size(),
                rows.size(),
                escaped,
                escaped > 0,
                seconds,
                missionsCompleted,
                missionsTarget,
                host.nickname(),
                host.version(),
                members);
    }

    // 대표와 인원은 첫 단계, 결과는 마지막 단계를 따른다. 총 시간은 단계 시간의 합이다.
    private static GameSummary summarize(String gameId, List<StageRecord> stages) {
        StageRecord first = stages.get(0);
        StageRecord last = stages.get(stages.size() - 1);
        Integer total = null;
        for (StageRecord stage : stages) {
            if (stage.seconds() != null) {
                total = (total == null ? 0 : total) + stage.seconds();
            }
        }

        return new GameSummary(
                gameId,
                first.playedAt(),
                first.hostNickname(),
                first.players(),
                last.stage(),
                stages.size(),
                last.success(),
                last.escaped(),
                total,
                last.version());
    }

    // 방장이 보낸 결과. 방장 표시가 없는 옛 기록은 가장 먼저 보낸 사람을 대표로 쓴다.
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
            String matchId,
            String playerId,
            boolean account,
            OffsetDateTime createdAt,
            String nickname,
            Boolean host,
            boolean escaped,
            String outcome,
            Integer players,
            Integer stage,
            Integer seconds,
            Integer missionsCompleted,
            Integer missionsTarget,
            String version,
            PlayerStats stats) {

        MatchPlayer toPlayer(boolean representative) {
            String result = outcome != null ? outcome : escaped ? "escaped" : "dead";
            // 게스트는 개인 전적이 없으므로 플레이어 ID를 내보내지 않는다.
            return new MatchPlayer(
                    account ? playerId : null, nickname, result, escaped, representative, stats);
        }
    }

    // stage는 마지막(가장 높은) 단계, cleared는 그 단계에서 누군가 탈출했는지다.
    public record GameSummary(
            String gameId,
            OffsetDateTime playedAt,
            String hostNickname,
            int players,
            Integer stage,
            int stages,
            boolean cleared,
            int escaped,
            Integer seconds,
            String version) {}

    public record StageRecord(
            String matchId,
            Integer stage,
            OffsetDateTime playedAt,
            int players,
            int reported,
            int escaped,
            boolean success,
            Integer seconds,
            Integer missionsCompleted,
            Integer missionsTarget,
            String hostNickname,
            String version,
            List<MatchPlayer> members) {}

    // host는 그 단계의 대표(방장, 표시가 없으면 가장 먼저 보낸 사람)다.
    public record MatchPlayer(
            String playerId,
            String nickname,
            String outcome,
            boolean escaped,
            boolean host,
            PlayerStats stats) {}

    // 저장된 "A,B" 칭호 문자열을 목록으로. 없으면 빈 목록.
    public static List<String> splitTitles(String titles) {
        if (titles == null || titles.isBlank()) {
            return List.of();
        }
        return List.of(titles.split(","));
    }

    // 한 사람의 한 단계 기록(S15P31E107-439). 1.0.7까지의 기록은 모두 null이다.
    // distance는 m, survivalSeconds·callSeconds는 초. 칭호·부활·추격(S15P31E107-462)은 그 전 기록이면 null·빈 목록이다.
    public record PlayerStats(
            Integer missionsDone,
            Integer hits,
            Integer survivalSeconds,
            Integer distance,
            Integer callSeconds,
            Integer mimicked,
            Integer chased,
            Boolean diedInCall,
            Integer revived,
            Integer revives,
            Integer deaths,
            List<String> titles) {}

    public record GameDetail(GameSummary game, List<StageRecord> stages) {}
}
