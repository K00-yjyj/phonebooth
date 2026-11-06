package com.ssafy.backend;

import static org.hamcrest.Matchers.hasSize;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.transaction.annotation.Transactional;

/** 개인 전적과 랭킹의 사망·플레이 시간, 전적 팀원의 플레이어 ID. */
@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class PlayerEndpointTests {
    @Autowired private MockMvc mockMvc;
    @Autowired private org.springframework.jdbc.core.JdbcTemplate jdbc;
    private TestAccounts accounts;

    @org.junit.jupiter.api.BeforeEach
    void setUpAccounts() {
        accounts = new TestAccounts(mockMvc);
    }

    private String idOf(String nickname) {
        return jdbc.queryForObject(
                "SELECT player_id FROM player_stats WHERE nickname = ?", String.class, nickname);
    }

    @Test
    void profileCollectsOnePlayersRecords() throws Exception {
        // 한 게임: 1단계(둘 다 탈출) → 2단계(A 사망, B 낙오). 다른 게임: A 혼자 1단계 사망.
        send("stage-0001", "run-00000001", 1, "playerA", "봉민", "escaped", 240);
        send("stage-0001", "run-00000001", 1, "playerB", "윤지", "escaped", 240);
        send("stage-0002", "run-00000001", 2, "playerA", "봉민", "dead", 300);
        send("stage-0002", "run-00000001", 2, "playerB", "윤지", "leftBehind", 300);
        send("solo-0001", null, 1, "playerA", "봉민", "dead", 120);

        mockMvc.perform(get("/players/" + idOf("봉민")))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.nickname").value("봉민"))
                .andExpect(jsonPath("$.rank").value(1))
                .andExpect(jsonPath("$.bestStage").value(2))
                .andExpect(jsonPath("$.matches").value(3))
                .andExpect(jsonPath("$.escapes").value(1))
                .andExpect(jsonPath("$.deaths").value(2))
                .andExpect(jsonPath("$.leftBehind").value(0))
                .andExpect(jsonPath("$.games").value(2))
                .andExpect(jsonPath("$.seconds").value(660))
                .andExpect(jsonPath("$.longest").value(300))
                .andExpect(jsonPath("$.stages", hasSize(2)))
                .andExpect(jsonPath("$.stages[0].stage").value(1))
                .andExpect(jsonPath("$.stages[0].plays").value(2))
                .andExpect(jsonPath("$.stages[0].escapes").value(1))
                .andExpect(jsonPath("$.stages[0].fastest").value(240))
                .andExpect(jsonPath("$.recentGames", hasSize(2)))
                .andExpect(jsonPath("$.teammates", hasSize(1)))
                .andExpect(jsonPath("$.teammates[0].nickname").value("윤지"))
                .andExpect(jsonPath("$.teammates[0].games").value(1));

        mockMvc.perform(get("/players/" + idOf("윤지")))
                .andExpect(jsonPath("$.leftBehind").value(1))
                .andExpect(jsonPath("$.rank").value(1));

        mockMvc.perform(get("/rankings"))
                .andExpect(jsonPath("$.items[0].deaths").isNumber())
                .andExpect(jsonPath("$.items[0].seconds").isNumber());

        mockMvc.perform(get("/matches/run-00000001"))
                .andExpect(jsonPath("$.stages[0].members[0].playerId").exists());
    }

    @Test
    void bestStageCountsRoundsOfClampedLegacyGames() throws Exception {
        // 1.0.9 이전 게임은 4판째도 단계를 3으로 보냈다. 최고 단계·단계별 통계·최근 게임이 모두 4판째를 4단계로 본다.
        send("legacy-0001", "run-00000002", 1, "playerA", "봉민", "escaped", 300);
        send("legacy-0002", "run-00000002", 2, "playerA", "봉민", "escaped", 300);
        send("legacy-0003", "run-00000002", 3, "playerA", "봉민", "escaped", 300);
        send("legacy-0004", "run-00000002", 3, "playerA", "봉민", "dead", 300);

        mockMvc.perform(get("/players/" + idOf("봉민")))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.bestStage").value(4))
                .andExpect(jsonPath("$.stages", hasSize(4)))
                .andExpect(jsonPath("$.stages[3].stage").value(4))
                .andExpect(jsonPath("$.stages[3].plays").value(1))
                .andExpect(jsonPath("$.recentGames[0].stage").value(4))
                .andExpect(jsonPath("$.recentGames[0].game.stage").value(4));

        mockMvc.perform(get("/rankings")).andExpect(jsonPath("$.items[0].bestStage").value(4));
    }

    @Test
    void unknownPlayerIsNotFound() throws Exception {
        mockMvc.perform(get("/players/nobody")).andExpect(status().isNotFound());
    }

    private void send(
            String matchId,
            String runId,
            int stage,
            String playerId,
            String nickname,
            String outcome,
            int seconds)
            throws Exception {
        boolean escaped = outcome.equals("escaped");
        String body =
                String.format(
                        "{\"matchId\":\"%s\",\"playerId\":\"%s\",\"nickname\":\"%s\",\"escaped\":%s,"
                                + "\"outcome\":\"%s\",\"players\":2,\"difficulty\":%d,\"seconds\":%d,"
                                + "\"missionsCompleted\":4,\"missionsTarget\":4%s}",
                        matchId,
                        playerId,
                        nickname,
                        escaped,
                        outcome,
                        stage,
                        seconds,
                        runId == null ? "" : ",\"runId\":\"" + runId + "\"");
        mockMvc.perform(
                        post("/game/results")
                                .header("X-Game-Key", GameResultEndpointTests.KEY)
                                .header("Authorization", accounts.bearer(nickname))
                                .contentType(MediaType.APPLICATION_JSON)
                                .content(body))
                .andExpect(status().isCreated());
    }
}
