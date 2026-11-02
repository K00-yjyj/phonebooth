package com.ssafy.backend;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.transaction.annotation.Transactional;

/** 같은 플레이어가 짧은 간격으로 다른 판 결과를 연달아 보내면 거절한다. 같은 판 재전송은 그대로 200이다. */
@SpringBootTest(properties = "app.game.min-result-interval-seconds=60")
@AutoConfigureMockMvc
@Transactional
class GameResultIntervalTests {
    @Autowired private MockMvc mockMvc;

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
