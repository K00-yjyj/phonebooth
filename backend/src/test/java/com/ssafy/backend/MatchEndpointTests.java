package com.ssafy.backend;

import static org.hamcrest.Matchers.hasSize;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import java.time.OffsetDateTime;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.transaction.annotation.Transactional;

/** 게임 단위 전적: 이어진 단계는 한 게임으로 묶고, 목록은 방장을 대표로, 상세는 단계별 팀원을 보여 준다. */
@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class MatchEndpointTests {
    @Autowired private MockMvc mockMvc;
    @Autowired private JdbcTemplate jdbc;
    private TestAccounts accounts;

    @org.junit.jupiter.api.BeforeEach
    void setUpAccounts() {
        accounts = new TestAccounts(mockMvc);
    }

    @Test
    void stagesOfOneRunAreOneGame() throws Exception {
        // 한 게임: 1단계 둘 다 탈출 → 2단계 방장만 사망(실패).
        send("stage-0001", "run-00000001", 1, "playerA", "봉민", "escaped", true);
        send("stage-0001", "run-00000001", 1, "playerB", "윤지", "escaped", false);
        send("stage-0002", "run-00000001", 2, "playerA", "봉민", "dead", true);
        send("stage-0002", "run-00000001", 2, "playerB", "윤지", "dead", false);
        // 옛 기록: run_id 없이 판 하나가 한 게임이다.
        send("match-0009", null, 1, "playerC", "수원", "dead", null);
        jdbc.update(
                "UPDATE game_results SET created_at = ? WHERE match_id = 'match-0009'",
                OffsetDateTime.now().minusMinutes(30));
        jdbc.update(
                "UPDATE game_results SET created_at = ? WHERE match_id = 'stage-0001'",
                OffsetDateTime.now().minusMinutes(10));

        mockMvc.perform(get("/matches"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.totalElements").value(2))
                .andExpect(jsonPath("$.items[0].gameId").value("run-00000001"))
                .andExpect(jsonPath("$.items[0].hostNickname").value("봉민"))
                .andExpect(jsonPath("$.items[0].stage").value(2))
                .andExpect(jsonPath("$.items[0].stages").value(2))
                .andExpect(jsonPath("$.items[0].cleared").value(false))
                .andExpect(jsonPath("$.items[0].seconds").value(600))
                .andExpect(jsonPath("$.items[1].gameId").value("match-0009"))
                .andExpect(jsonPath("$.items[1].hostNickname").value("수원"));

        mockMvc.perform(get("/matches/run-00000001"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.game.stage").value(2))
                .andExpect(jsonPath("$.stages", hasSize(2)))
                .andExpect(jsonPath("$.stages[0].stage").value(1))
                .andExpect(jsonPath("$.stages[0].success").value(true))
                .andExpect(jsonPath("$.stages[0].members", hasSize(2)))
                .andExpect(jsonPath("$.stages[0].members[0].nickname").value("봉민"))
                .andExpect(jsonPath("$.stages[0].members[0].host").value(true))
                .andExpect(jsonPath("$.stages[1].stage").value(2))
                .andExpect(jsonPath("$.stages[1].success").value(false))
                .andExpect(jsonPath("$.stages[1].members[1].outcome").value("dead"));
    }

    @Test
    void rankingPutsHigherStageFirst() throws Exception {
        // A는 1단계만 두 번 탈출, B는 2단계까지 갔지만 탈출은 1번.
        send("match-0101", null, 1, "playerA", "봉민", "escaped", true);
        send("match-0102", null, 1, "playerA", "봉민", "escaped", true);
        send("match-0201", "run-00000002", 1, "playerB", "윤지", "escaped", true);
        send("match-0202", "run-00000002", 2, "playerB", "윤지", "dead", true);

        mockMvc.perform(get("/rankings"))
                .andExpect(jsonPath("$.items[0].nickname").value("윤지"))
                .andExpect(jsonPath("$.items[0].bestStage").value(2))
                .andExpect(jsonPath("$.items[0].rank").value(1))
                .andExpect(jsonPath("$.items[1].nickname").value("봉민"))
                .andExpect(jsonPath("$.items[1].bestStage").value(1))
                .andExpect(jsonPath("$.items[1].escapes").value(2))
                .andExpect(jsonPath("$.items[1].rank").value(2));
    }

    @Test
    void guestTeammateHasNoProfileLink() throws Exception {
        send("match-0001", null, 1, "playerA", "봉민", "dead", true);
        mockMvc.perform(
                        post("/game/results")
                                .header("X-Game-Key", GameResultEndpointTests.KEY)
                                .contentType(MediaType.APPLICATION_JSON)
                                .content(
                                        "{\"matchId\":\"match-0001\",\"playerId\":\"guestpc\","
                                                + "\"nickname\":\"guest0042\",\"escaped\":false,"
                                                + "\"outcome\":\"dead\",\"difficulty\":1}"))
                .andExpect(status().isCreated());

        mockMvc.perform(get("/matches/match-0001"))
                .andExpect(jsonPath("$.stages[0].members", hasSize(2)))
                .andExpect(jsonPath("$.stages[0].members[1].nickname").value("guest0042"))
                .andExpect(jsonPath("$.stages[0].members[1].playerId").doesNotExist());
    }

    @Test
    void unknownGameIsNotFoundAndBadPageIsRejected() throws Exception {
        mockMvc.perform(get("/matches/nope-nope")).andExpect(status().isNotFound());
        mockMvc.perform(get("/matches?size=0")).andExpect(status().isBadRequest());
        mockMvc.perform(get("/matches"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(0)));
    }

    @Test
    void clampedLegacyStagesCountRounds() throws Exception {
        // 1.0.9 이전 게임은 4판째부터 단계를 3으로 보냈다. 판 순서로 세어 6단계까지 간 것으로 본다.
        int[] sent = {1, 2, 3, 3, 3, 3};
        for (int i = 0; i < sent.length; i++) {
            String matchId = "legacy-000" + (i + 1);
            send(
                    matchId,
                    "run-00000002",
                    sent[i],
                    "playerA",
                    "봉민",
                    i == 5 ? "dead" : "escaped",
                    true);
            jdbc.update(
                    "UPDATE game_results SET created_at = ? WHERE match_id = ?",
                    OffsetDateTime.now().minusMinutes(60 - i * 10),
                    matchId);
        }
        // 5단계에서 시작한 게임은 보낸 값을 그대로 쓴다.
        send("start5-0001", "run-00000003", 5, "playerB", "윤지", "dead", true);

        mockMvc.perform(get("/matches/run-00000002"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.game.stage").value(6))
                .andExpect(jsonPath("$.game.stages").value(6))
                .andExpect(jsonPath("$.game.cleared").value(false))
                .andExpect(jsonPath("$.stages[2].stage").value(3))
                .andExpect(jsonPath("$.stages[3].stage").value(4))
                .andExpect(jsonPath("$.stages[5].stage").value(6));
        mockMvc.perform(get("/matches/run-00000003"))
                .andExpect(jsonPath("$.game.stage").value(5))
                .andExpect(jsonPath("$.stages[0].stage").value(5));
    }

    private void send(
            String matchId,
            String runId,
            int stage,
            String playerId,
            String nickname,
            String outcome,
            Boolean host)
            throws Exception {
        boolean escaped = outcome.equals("escaped");
        String body =
                String.format(
                        "{\"matchId\":\"%s\",\"playerId\":\"%s\",\"nickname\":\"%s\",\"escaped\":%s,"
                                + "\"outcome\":\"%s\",\"players\":2,\"difficulty\":%d,\"seconds\":300,"
                                + "\"missionsCompleted\":4,\"missionsTarget\":4%s%s}",
                        matchId,
                        playerId,
                        nickname,
                        escaped,
                        outcome,
                        stage,
                        host == null ? "" : ",\"host\":" + host,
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
