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

/** 게임이 판마다 보내는 내 결과가 탈출 랭킹에 더해진다. */
@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class GameResultEndpointTests {
    @Autowired private MockMvc mockMvc;
    @Autowired private JdbcTemplate jdbc;

    @Test
    void resultsAccumulateIntoRanking() throws Exception {
        send("match-0001", "playerA", "봉민", true).andExpect(status().isCreated());
        send("match-0001", "playerB", "윤지", false).andExpect(status().isCreated());
        send("match-0002", "playerA", "봉민2", true).andExpect(status().isCreated());
        send("match-0002", "playerB", "윤지", true).andExpect(status().isCreated());
        send("match-0003", "playerB", "윤지", true).andExpect(status().isCreated());

        mockMvc.perform(get("/rankings"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items[0].playerId").value("playerA"))
                .andExpect(jsonPath("$.items[0].nickname").value("봉민2"))
                .andExpect(jsonPath("$.items[0].escapes").value(2))
                .andExpect(jsonPath("$.items[0].matches").value(2))
                .andExpect(jsonPath("$.items[1].playerId").value("playerB"))
                .andExpect(jsonPath("$.items[1].escapes").value(2))
                .andExpect(jsonPath("$.items[1].matches").value(3));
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
        mockMvc.perform(
                        post("/game/results")
                                .contentType(MediaType.APPLICATION_JSON)
                                .content(
                                        "{\"matchId\":\"match-0009\",\"playerId\":\"playerA\","
                                                + "\"nickname\":\"봉민\",\"escaped\":true,"
                                                + "\"outcome\":\"escaped\",\"players\":4,\"difficulty\":2,"
                                                + "\"seconds\":431,\"missionsCompleted\":6,"
                                                + "\"missionsTarget\":6,\"version\":\"0.3.1\"}"))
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

    @ParameterizedTest
    @ValueSource(
            strings = {
                "{\"matchId\":\"short\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":true}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p q\",\"nickname\":\"a\",\"escaped\":true}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\" \",\"escaped\":true}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"<b>\",\"escaped\":true}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"12345678901234567\",\"escaped\":true}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\"}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":true,\"players\":0}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":true,\"seconds\":-1}",
                "{\"matchId\":\"match-0001\",\"playerId\":\"p\",\"nickname\":\"a\",\"escaped\":true,\"outcome\":\"won\"}"
            })
    void invalidResultIsRejected(String body) throws Exception {
        mockMvc.perform(post("/game/results").contentType(MediaType.APPLICATION_JSON).content(body))
                .andExpect(status().isBadRequest());
    }

    private ResultActions send(String matchId, String playerId, String nickname, boolean escaped)
            throws Exception {
        String body =
                String.format(
                        "{\"matchId\":\"%s\",\"playerId\":\"%s\",\"nickname\":\"%s\",\"escaped\":%s}",
                        matchId, playerId, nickname, escaped);
        return mockMvc.perform(
                post("/game/results").contentType(MediaType.APPLICATION_JSON).content(body));
    }
}
