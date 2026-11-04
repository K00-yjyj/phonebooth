package com.ssafy.backend;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.ResultActions;
import org.springframework.transaction.annotation.Transactional;

/** 게임이 판마다 보내는 내 결과가 탈출 랭킹에 더해진다. 키가 틀리거나 말이 안 되는 결과는 거절한다. */
@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class GameResultEndpointTests {
    static final String KEY = "test-key";

    @Autowired private MockMvc mockMvc;
    @Autowired private JdbcTemplate jdbc;
    private TestAccounts accounts;

    @org.junit.jupiter.api.BeforeEach
    void setUpAccounts() {
        accounts = new TestAccounts(mockMvc);
    }

    @Test
    void resultsAccumulateIntoRanking() throws Exception {
        send("match-0001", "playerA", "봉민", true).andExpect(status().isCreated());
        send("match-0001", "playerB", "윤지", false).andExpect(status().isCreated());
        send("match-0002", "playerA", "봉민", true).andExpect(status().isCreated());
        send("match-0002", "playerB", "윤지", true).andExpect(status().isCreated());
        send("match-0003", "playerB", "윤지", true).andExpect(status().isCreated());

        mockMvc.perform(get("/rankings"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items[0].nickname").value("봉민"))
                .andExpect(jsonPath("$.items[0].escapes").value(2))
                .andExpect(jsonPath("$.items[0].matches").value(2))
                .andExpect(jsonPath("$.items[1].nickname").value("윤지"))
                .andExpect(jsonPath("$.items[1].escapes").value(2))
                .andExpect(jsonPath("$.items[1].matches").value(3));
    }

    @Test
    void rankingsCanBeSortedByColumn() throws Exception {
        send("match-0001", "playerA", "봉민", true).andExpect(status().isCreated());
        send("match-0002", "playerA", "봉민", true).andExpect(status().isCreated());
        send("match-0001", "playerB", "윤지", false).andExpect(status().isCreated());
        send("match-0002", "playerB", "윤지", true).andExpect(status().isCreated());
        send("match-0003", "playerB", "윤지", false).andExpect(status().isCreated());

        // 봉민 2탈출/2판(1위), 윤지 1탈출/3판(2위). 플레이 수 내림차순이면 윤지가 먼저지만 순위 숫자는 랭킹 기준 그대로다.
        mockMvc.perform(get("/rankings").param("sort", "matches").param("order", "desc"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items[0].nickname").value("윤지"))
                .andExpect(jsonPath("$.items[0].rank").value(2))
                .andExpect(jsonPath("$.items[1].nickname").value("봉민"));
        mockMvc.perform(get("/rankings").param("sort", "escapeRate").param("order", "asc"))
                .andExpect(jsonPath("$.items[0].nickname").value("윤지"));
        mockMvc.perform(get("/rankings").param("sort", "rank").param("order", "desc"))
                .andExpect(jsonPath("$.items[0].nickname").value("윤지"));
        mockMvc.perform(get("/rankings").param("sort", "nickname"))
                .andExpect(status().isBadRequest());
        mockMvc.perform(get("/rankings").param("order", "up")).andExpect(status().isBadRequest());
    }

    @Test
    void guestResultIsInMatchHistoryButNotRanked() throws Exception {
        sendRaw(KEY, body("match-0001", "guestpc1", "guest1234", true))
                .andExpect(status().isCreated());

        mockMvc.perform(get("/rankings")).andExpect(jsonPath("$.totalElements").value(0));
        mockMvc.perform(get("/matches"))
                .andExpect(jsonPath("$.totalElements").value(1))
                .andExpect(jsonPath("$.items[0].hostNickname").value("guest1234"));
        mockMvc.perform(get("/matches/match-0001"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.stages[0].members[0].playerId").doesNotExist());
        mockMvc.perform(get("/players/guestpc1")).andExpect(status().isNotFound());
        assertEquals(
                1,
                jdbc.queryForObject(
                        "SELECT COUNT(*) FROM game_results WHERE player_id = 'guestpc1' AND user_id IS NULL",
                        Integer.class));
    }

    @Test
    void accountNicknameReplacesSentNickname() throws Exception {
        String bearer = accounts.bearer("계정닉");
        mockMvc.perform(
                        post("/game/results")
                                .header("X-Game-Key", KEY)
                                .header("Authorization", bearer)
                                .contentType(MediaType.APPLICATION_JSON)
                                .content(body("match-0001", "anypc", "아무거나", true)))
                .andExpect(status().isCreated());

        mockMvc.perform(get("/rankings"))
                .andExpect(jsonPath("$.items[0].nickname").value("계정닉"))
                .andExpect(
                        jsonPath("$.items[0].playerId")
                                .value(org.hamcrest.Matchers.startsWith("user-")));
    }

    @Test
    void sameMatchIsCountedOnce() throws Exception {
        send("match-0001", "playerA", "봉민", true).andExpect(status().isCreated());
        send("match-0001", "playerA", "봉민", true).andExpect(status().isOk());

        mockMvc.perform(get("/rankings"))
                .andExpect(jsonPath("$.items[0].escapes").value(1))
                .andExpect(jsonPath("$.items[0].matches").value(1));
    }

    @Test
    void matchDetailsAreKeptForLaterRecalculation() throws Exception {
        sendRaw(
                        KEY,
                        "{\"matchId\":\"match-0009\",\"playerId\":\"playerA\",\"nickname\":\"봉민\","
                                + "\"escaped\":true,\"outcome\":\"escaped\",\"players\":4,"
                                + "\"difficulty\":2,\"seconds\":431,\"missionsCompleted\":6,"
                                + "\"missionsTarget\":6,\"version\":\"0.3.1\"}")
                .andExpect(status().isCreated());

        var row =
                jdbc.queryForMap(
                        "SELECT outcome, players, difficulty, seconds, missions_completed,"
                                + " game_version FROM game_results WHERE match_id = ?",
                        "match-0009");
        assertEquals(4, ((Number) row.get("PLAYERS")).intValue());
        assertEquals(2, ((Number) row.get("DIFFICULTY")).intValue());
        assertEquals(431, ((Number) row.get("SECONDS")).intValue());
        assertEquals("escaped", row.get("OUTCOME"));
        assertEquals(6, ((Number) row.get("MISSIONS_COMPLETED")).intValue());
        assertEquals("0.3.1", row.get("GAME_VERSION"));
    }

    @Test
    void playerStatsAreShownInMatchDetailAndProfile() throws Exception {
        String stats =
                ",\"missionsDone\":2,\"hits\":1,\"survivalSeconds\":250,\"distance\":420,"
                        + "\"callSeconds\":35,\"mimicked\":3,\"chased\":2,\"diedInCall\":true,"
                        + "\"revived\":1,\"revives\":0,\"deaths\":1,"
                        + "\"titles\":[\"WalkingSandbag\",\"Marathoner\"]}";
        String withStats = body("match-0007", "anypc", "봉민", false).replaceFirst("}$", stats);
        mockMvc.perform(
                        post("/game/results")
                                .header("X-Game-Key", KEY)
                                .header("Authorization", accounts.bearer("봉민"))
                                .contentType(MediaType.APPLICATION_JSON)
                                .content(withStats))
                .andExpect(status().isCreated());
        // 1.0.7까지처럼 값을 보내지 않은 판은 null로 남는다.
        send("match-0008", "playerB", "윤지", false).andExpect(status().isCreated());

        mockMvc.perform(get("/matches/match-0007"))
                .andExpect(jsonPath("$.stages[0].members[0].stats.missionsDone").value(2))
                .andExpect(jsonPath("$.stages[0].members[0].stats.hits").value(1))
                .andExpect(jsonPath("$.stages[0].members[0].stats.survivalSeconds").value(250))
                .andExpect(jsonPath("$.stages[0].members[0].stats.distance").value(420))
                .andExpect(jsonPath("$.stages[0].members[0].stats.callSeconds").value(35))
                .andExpect(jsonPath("$.stages[0].members[0].stats.chased").value(2))
                .andExpect(jsonPath("$.stages[0].members[0].stats.diedInCall").value(true))
                .andExpect(jsonPath("$.stages[0].members[0].stats.revived").value(1))
                .andExpect(
                        jsonPath("$.stages[0].members[0].stats.titles[0]").value("WalkingSandbag"))
                .andExpect(jsonPath("$.stages[0].members[0].stats.titles[1]").value("Marathoner"));
        mockMvc.perform(get("/matches/match-0008"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.stages[0].members[0].stats.missionsDone").doesNotExist())
                .andExpect(jsonPath("$.stages[0].members[0].stats.titles").isEmpty());

        String playerId =
                jdbc.queryForObject(
                        "SELECT player_id FROM game_results WHERE match_id = 'match-0007'",
                        String.class);
        mockMvc.perform(get("/players/" + playerId))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.totals.missionsDone").value(2))
                .andExpect(jsonPath("$.totals.hits").value(1))
                .andExpect(jsonPath("$.totals.longestSurvival").value(250))
                .andExpect(jsonPath("$.totals.distance").value(420))
                .andExpect(jsonPath("$.totals.callSeconds").value(35))
                .andExpect(jsonPath("$.totals.chased").value(2))
                .andExpect(jsonPath("$.totals.diedInCall").value(1))
                .andExpect(jsonPath("$.totals.revived").value(1))
                .andExpect(jsonPath("$.titles[0].kind").value("Marathoner"))
                .andExpect(jsonPath("$.titles[0].count").value(1))
                .andExpect(jsonPath("$.titles[1].kind").value("WalkingSandbag"));
    }

    @Test
    void malformedTitlesAreRejected() throws Exception {
        String bad =
                body("match-0010", "playerC", "봉민", false)
                        .replaceFirst("}$", ",\"titles\":[\"bad kind!\"]}");
        sendRaw(KEY, bad).andExpect(status().isBadRequest());
    }

    @Test
    void wrongOrMissingKeyIsForbidden() throws Exception {
        String body = body("match-0001", "playerA", "봉민", true);
        sendRaw("wrong-key", body).andExpect(status().isForbidden());
        mockMvc.perform(post("/game/results").contentType(MediaType.APPLICATION_JSON).content(body))
                .andExpect(status().isForbidden());
    }

    @ParameterizedTest
    @ValueSource(
            strings = {
                // 형식
                "{\"matchId\":\"short\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":false}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p q\",\"nickname\":\"a\",\"escaped\":false}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\" \",\"escaped\":false}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"<b>\",\"escaped\":false}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"12345678901234567\",\"escaped\":false}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\"}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":false,\"players\":0}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":false,\"seconds\":-1}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":false,\"outcome\":\"won\"}",
                // 개인 기록 범위
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":false,\"distance\":-1}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":false,\"hits\":101}",
                // 말이 안 되는 결과: 미션 정보 없는 탈출, 목표 미달 탈출, 너무 짧은 탈출, 시간 없는 탈출, 종류 불일치
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":true,\"seconds\":300}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":true,\"seconds\":300,\"missionsCompleted\":3,\"missionsTarget\":4}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":true,\"seconds\":20,\"missionsCompleted\":4,\"missionsTarget\":4}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":true,\"missionsCompleted\":4,\"missionsTarget\":4}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":false,\"outcome\":\"escaped\"}"
            })
    void invalidResultIsRejected(String body) throws Exception {
        sendRaw(KEY, body).andExpect(status().isBadRequest());
    }

    // 정상 판처럼 보이는 결과(2인, 300초, 미션 4/4).
    static String body(String matchId, String playerId, String nickname, boolean escaped) {
        return String.format(
                "{\"matchId\":\"%s\",\"playerId\":\"%s\",\"nickname\":\"%s\",\"escaped\":%s,"
                        + "\"outcome\":\"%s\",\"players\":2,\"seconds\":300,"
                        + "\"missionsCompleted\":4,\"missionsTarget\":4}",
                matchId, playerId, nickname, escaped, escaped ? "escaped" : "dead");
    }

    private ResultActions send(String matchId, String playerId, String nickname, boolean escaped)
            throws Exception {
        return mockMvc.perform(
                post("/game/results")
                        .header("X-Game-Key", KEY)
                        .header("Authorization", accounts.bearer(nickname))
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(body(matchId, playerId, nickname, escaped)));
    }

    private ResultActions sendRaw(String key, String body) throws Exception {
        return mockMvc.perform(
                post("/game/results")
                        .header("X-Game-Key", key)
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(body));
    }
}
