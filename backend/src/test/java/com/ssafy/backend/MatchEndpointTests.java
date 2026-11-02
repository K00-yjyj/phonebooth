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

/** 판 단위 전적: 목록은 방장을 대표로, 상세는 팀원 전원을 보여 준다. */
@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class MatchEndpointTests {
    @Autowired private MockMvc mockMvc;
    @Autowired private JdbcTemplate jdbc;

    @Test
    void matchesGroupResultsWithHostAsRepresentative() throws Exception {
        // 첫 판: 방장 표시 없는 옛 기록(1.0.6)이라 먼저 보낸 사람이 대표다.
        send("match-0001", "playerA", "봉민", "escaped", null);
        send("match-0001", "playerB", "윤지", "dead", null);
        // 두 번째 판: 나중에 보냈어도 방장이 대표다.
        send("match-0002", "playerB", "윤지", "dead", false);
        send("match-0002", "playerC", "수원", "escaped", true);
        // 한 테스트 트랜잭션 안에서는 기록 시각이 모두 같으므로 첫 판을 앞당겨 순서를 만든다.
        jdbc.update(
                "UPDATE game_results SET created_at = ? WHERE match_id = 'match-0001'",
                OffsetDateTime.now().minusMinutes(10));

        mockMvc.perform(get("/matches"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.totalElements").value(2))
                .andExpect(jsonPath("$.items", hasSize(2)))
                .andExpect(jsonPath("$.items[0].matchId").value("match-0002"))
                .andExpect(jsonPath("$.items[0].hostNickname").value("수원"))
                .andExpect(jsonPath("$.items[0].players").value(2))
                .andExpect(jsonPath("$.items[0].escaped").value(1))
                .andExpect(jsonPath("$.items[0].success").value(true))
                .andExpect(jsonPath("$.items[0].seconds").value(300))
                .andExpect(jsonPath("$.items[0].missionsCompleted").value(4))
                .andExpect(jsonPath("$.items[1].hostNickname").value("봉민"));

        mockMvc.perform(get("/matches/match-0002"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.match.hostNickname").value("수원"))
                .andExpect(jsonPath("$.members", hasSize(2)))
                .andExpect(jsonPath("$.members[0].nickname").value("수원"))
                .andExpect(jsonPath("$.members[0].host").value(true))
                .andExpect(jsonPath("$.members[0].outcome").value("escaped"))
                .andExpect(jsonPath("$.members[1].nickname").value("윤지"))
                .andExpect(jsonPath("$.members[1].host").value(false))
                .andExpect(jsonPath("$.members[1].outcome").value("dead"));
    }

    @Test
    void nicknameIsKeptPerMatch() throws Exception {
        send("match-0001", "playerA", "옛이름", "dead", true);
        send("match-0002", "playerA", "새이름", "dead", true);

        mockMvc.perform(get("/matches/match-0001"))
                .andExpect(jsonPath("$.members[0].nickname").value("옛이름"));
    }

    @Test
    void unknownMatchIsNotFoundAndBadPageIsRejected() throws Exception {
        mockMvc.perform(get("/matches/nope-nope")).andExpect(status().isNotFound());
        mockMvc.perform(get("/matches?size=0")).andExpect(status().isBadRequest());
        mockMvc.perform(get("/matches"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(0)));
    }

    private void send(
            String matchId, String playerId, String nickname, String outcome, Boolean host)
            throws Exception {
        boolean escaped = outcome.equals("escaped");
        String body =
                String.format(
                        "{\"matchId\":\"%s\",\"playerId\":\"%s\",\"nickname\":\"%s\",\"escaped\":%s,"
                                + "\"outcome\":\"%s\",\"players\":2,\"difficulty\":1,\"seconds\":300,"
                                + "\"missionsCompleted\":4,\"missionsTarget\":4%s}",
                        matchId,
                        playerId,
                        nickname,
                        escaped,
                        outcome,
                        host == null ? "" : ",\"host\":" + host);
        mockMvc.perform(
                        post("/game/results")
                                .header("X-Game-Key", GameResultEndpointTests.KEY)
                                .contentType(MediaType.APPLICATION_JSON)
                                .content(body))
                .andExpect(status().isCreated());
    }
}
