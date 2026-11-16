package com.ssafy.backend;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.test.web.servlet.MockMvc;

/** 같은 플레이어가 짧은 간격으로 다른 판 결과를 연달아 보내면 거절한다. 같은 판 재전송은 그대로 200이다. */
// 요청마다 실제처럼 각자 트랜잭션으로 돈다. 테스트 전체를 한 트랜잭션으로 묶으면 429 거절이 묶음 전체를 rollback-only로
// 만들어 다음 요청의 savepoint(GameResultService)가 실패하므로, 대신 끝나고 넣은 줄을 지운다.
@SpringBootTest(properties = "app.game.min-result-interval-seconds=60")
@AutoConfigureMockMvc
class GameResultIntervalTests {
    @Autowired private MockMvc mockMvc;
    @Autowired private JdbcTemplate jdbc;

    @AfterEach
    void removeResults() {
        jdbc.update("DELETE FROM game_results WHERE match_id IN ('match-0001', 'match-0002')");
    }

    @Test
    void rapidResultsFromSamePlayerAreRejected() throws Exception {
        send(GameResultEndpointTests.body("match-0001", "playerA", "봉민", true))
                .andExpect(status().isCreated());
        send(GameResultEndpointTests.body("match-0001", "playerA", "봉민", true))
                .andExpect(status().isOk());
        send(GameResultEndpointTests.body("match-0002", "playerA", "봉민", true))
                .andExpect(status().isTooManyRequests());
        send(GameResultEndpointTests.body("match-0002", "playerB", "윤지", true))
                .andExpect(status().isCreated());
    }

    private org.springframework.test.web.servlet.ResultActions send(String body) throws Exception {
        return mockMvc.perform(
                post("/game/results")
                        .header("X-Game-Key", GameResultEndpointTests.KEY)
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(body));
    }
}
