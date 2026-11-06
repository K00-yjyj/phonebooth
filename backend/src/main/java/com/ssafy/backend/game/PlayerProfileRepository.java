package com.ssafy.backend.game;

import com.ssafy.backend.game.MatchHistoryRepository.GameSummary;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Optional;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Repository;
import org.springframework.transaction.annotation.Transactional;

// 사이트 개인 전적. 랭킹 집계(player_stats)와 판 결과 원본(game_results)에서 한 사람의 기록을 모은다.
@Repository
@Transactional(readOnly = true)
public class PlayerProfileRepository {
    private static final int RECENT_GAMES = 10;
    private static final int TEAMMATES = 5;

    private final JdbcTemplate jdbc;
    private final MatchHistoryRepository games;

    public PlayerProfileRepository(JdbcTemplate jdbc, MatchHistoryRepository games) {
        this.jdbc = jdbc;
        this.games = games;
    }

    public Optional<PlayerProfile> profile(String playerId) {
        List<Map<String, Object>> stats =
                jdbc.queryForList(
                        "SELECT nickname, best_stage, escapes, matches FROM player_stats"
                                + " WHERE player_id = ? AND user_id IS NOT NULL",
                        playerId);
        if (stats.isEmpty()) {
            return Optional.empty();
        }

        Map<String, Object> stat = stats.get(0);
        int bestStage = number(stat.get("best_stage"));
        int escapes = number(stat.get("escapes"));
        long rank =
                jdbc.queryForObject(
                                "SELECT COUNT(*) FROM player_stats WHERE matches > 0"
                                        + " AND user_id IS NOT NULL AND"
                                        + " (best_stage > ? OR (best_stage = ? AND escapes > ?))",
                                Long.class,
                                bestStage,
                                bestStage,
                                escapes)
                        + 1;

        Map<String, Object> totals =
                jdbc.queryForMap(
                        "SELECT SUM(CASE WHEN outcome = 'dead' THEN 1 ELSE 0 END) AS deaths,"
                                + " SUM(CASE WHEN outcome = 'leftBehind' THEN 1 ELSE 0 END) AS left_behind,"
                                + " SUM(COALESCE(seconds, 0)) AS seconds, MAX(seconds) AS longest,"
                                + " COUNT(DISTINCT COALESCE(run_id, match_id)) AS games,"
                                + " MIN(created_at) AS first_at, MAX(created_at) AS last_at,"
                                + " SUM(missions_done) AS missions_done, SUM(hits) AS hits,"
                                + " MAX(survival_seconds) AS longest_survival,"
                                + " SUM(distance_m) AS distance, SUM(call_seconds) AS call_seconds,"
                                + " SUM(mimicked) AS mimicked, SUM(chased) AS chased,"
                                + " SUM(CASE WHEN died_in_call THEN 1 ELSE 0 END) AS died_in_call,"
                                + " SUM(revived) AS revived, SUM(revives) AS revives"
                                + " FROM game_results WHERE player_id = ?",
                        playerId);

        List<StageStat> stages =
                jdbc.query(
                        "SELECT ms.stage, COUNT(*) AS plays,"
                                + " SUM(CASE WHEN gr.escaped THEN 1 ELSE 0 END) AS escapes,"
                                + " MIN(CASE WHEN gr.escaped THEN gr.seconds END) AS fastest"
                                + " FROM game_results gr JOIN "
                                + MatchStages.SQL
                                + " ms ON ms.match_id = gr.match_id"
                                + " WHERE gr.player_id = ? AND ms.stage IS NOT NULL"
                                + " GROUP BY ms.stage ORDER BY ms.stage",
                        (row, index) ->
                                new StageStat(
                                        row.getInt("stage"),
                                        row.getInt("plays"),
                                        row.getInt("escapes"),
                                        (Integer) row.getObject("fastest")),
                        playerId);

        return Optional.of(
                new PlayerProfile(
                        playerId,
                        (String) stat.get("nickname"),
                        rank,
                        bestStage,
                        number(stat.get("matches")),
                        escapes,
                        number(totals.get("deaths")),
                        number(totals.get("left_behind")),
                        number(totals.get("games")),
                        longNumber(totals.get("seconds")),
                        integerOrNull(totals.get("longest")),
                        time(totals.get("first_at")),
                        time(totals.get("last_at")),
                        new Totals(
                                integerOrNull(totals.get("missions_done")),
                                integerOrNull(totals.get("hits")),
                                integerOrNull(totals.get("longest_survival")),
                                integerOrNull(totals.get("distance")),
                                integerOrNull(totals.get("call_seconds")),
                                integerOrNull(totals.get("mimicked")),
                                integerOrNull(totals.get("chased")),
                                integerOrNull(totals.get("died_in_call")),
                                integerOrNull(totals.get("revived")),
                                integerOrNull(totals.get("revives"))),
                        stages,
                        recentGames(playerId),
                        teammates(playerId),
                        titles(playerId)));
    }

    // 받은 칭호를 종류별로 세어 많이 받은 순으로. 칭호를 보낸 판이 없으면 빈 목록.
    private List<TitleCount> titles(String playerId) {
        Map<String, Integer> counts = new LinkedHashMap<>();
        jdbc.query(
                "SELECT titles FROM game_results WHERE player_id = ? AND titles IS NOT NULL",
                (row) -> {
                    for (String kind :
                            MatchHistoryRepository.splitTitles(row.getString("titles"))) {
                        counts.merge(kind, 1, Integer::sum);
                    }
                },
                playerId);
        List<TitleCount> result = new ArrayList<>();
        counts.forEach((kind, count) -> result.add(new TitleCount(kind, count)));
        result.sort(
                (a, b) ->
                        b.count() != a.count()
                                ? b.count() - a.count()
                                : a.kind().compareTo(b.kind()));
        return result;
    }

    // 최근 게임과 그 게임에서 이 사람의 마지막 단계 결과.
    private List<PlayerGame> recentGames(String playerId) {
        Map<String, String[]> mine = new LinkedHashMap<>();
        jdbc.query(
                "SELECT COALESCE(gr.run_id, gr.match_id) AS game_id, ms.stage, gr.outcome,"
                        + " gr.escaped FROM game_results gr JOIN "
                        + MatchStages.SQL
                        + " ms ON ms.match_id = gr.match_id"
                        + " WHERE gr.player_id = ? ORDER BY gr.created_at DESC, ms.stage DESC",
                (row) -> {
                    String id = row.getString("game_id");
                    if (mine.containsKey(id) || mine.size() >= RECENT_GAMES) {
                        return;
                    }
                    String outcome = row.getString("outcome");
                    mine.put(
                            id,
                            new String[] {
                                row.getString("stage"),
                                outcome != null
                                        ? outcome
                                        : row.getBoolean("escaped") ? "escaped" : "dead"
                            });
                },
                playerId);

        List<PlayerGame> items = new ArrayList<>();
        for (GameSummary game : games.summaries(new ArrayList<>(mine.keySet()))) {
            String[] own = mine.get(game.gameId());
            Integer stage = own[0] != null ? Integer.valueOf(own[0]) : null;
            items.add(new PlayerGame(game, stage, own[1]));
        }
        return items;
    }

    private List<Teammate> teammates(String playerId) {
        return jdbc.query(
                "SELECT other.player_id, ps.nickname,"
                        + " COUNT(DISTINCT COALESCE(other.run_id, other.match_id)) AS games"
                        + " FROM game_results mine JOIN game_results other"
                        + " ON other.match_id = mine.match_id AND other.player_id <> mine.player_id"
                        + " JOIN player_stats ps ON ps.player_id = other.player_id"
                        + " AND ps.user_id IS NOT NULL"
                        + " WHERE mine.player_id = ? GROUP BY other.player_id, ps.nickname"
                        + " ORDER BY games DESC, other.player_id LIMIT ?",
                (row, index) ->
                        new Teammate(
                                row.getString("player_id"),
                                row.getString("nickname"),
                                row.getInt("games")),
                playerId,
                TEAMMATES);
    }

    private static int number(Object value) {
        return value == null ? 0 : ((Number) value).intValue();
    }

    private static long longNumber(Object value) {
        return value == null ? 0 : ((Number) value).longValue();
    }

    private static Integer integerOrNull(Object value) {
        return value == null ? null : ((Number) value).intValue();
    }

    private static OffsetDateTime time(Object value) {
        if (value == null) {
            return null;
        }
        if (value instanceof OffsetDateTime offset) {
            return offset;
        }
        if (value instanceof java.time.Instant instant) {
            return instant.atOffset(java.time.ZoneOffset.UTC);
        }
        if (value instanceof java.sql.Timestamp timestamp) {
            return timestamp.toInstant().atOffset(java.time.ZoneOffset.UTC);
        }
        return OffsetDateTime.parse(value.toString());
    }

    // rank는 랭킹 화면과 같은 기준(최고 단계, 탈출 횟수)이다. longest는 가장 오래 걸린 단계 시간(초)이다.
    public record PlayerProfile(
            String playerId,
            String nickname,
            long rank,
            int bestStage,
            int matches,
            int escapes,
            int deaths,
            int leftBehind,
            int games,
            long seconds,
            Integer longest,
            OffsetDateTime firstPlayedAt,
            OffsetDateTime lastPlayedAt,
            Totals totals,
            List<StageStat> stages,
            List<PlayerGame> recentGames,
            List<Teammate> teammates,
            List<TitleCount> titles) {}

    // 칭호 종류 이름(게임 RoundTitleKind)과 받은 횟수(S15P31E107-462).
    public record TitleCount(String kind, int count) {}

    // fastest는 그 단계를 탈출한 판 중 가장 빨랐던 시간(초)이다.
    public record StageStat(int stage, int plays, int escapes, Integer fastest) {}

    public record PlayerGame(GameSummary game, Integer stage, String outcome) {}

    public record Teammate(String playerId, String nickname, int games) {}

    // 개인 기록 합계(S15P31E107-439). 값을 보낸 판(1.0.8부터)이 하나도 없으면 null이다.
    // longestSurvival은 한 단계에서 가장 오래 산 시간(초), distance는 m, callSeconds는 초.
    // mimicked·chased는 괴물에게 흉내·추격당한 횟수 합계, diedInCall은 통화 중 사망 판 수,
    // revived·revives는 재세동기로 살아난·살린 횟수 합계(S15P31E107-462).
    public record Totals(
            Integer missionsDone,
            Integer hits,
            Integer longestSurvival,
            Integer distance,
            Integer callSeconds,
            Integer mimicked,
            Integer chased,
            Integer diedInCall,
            Integer revived,
            Integer revives) {}
}
