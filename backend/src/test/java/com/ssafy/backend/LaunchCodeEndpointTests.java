package com.ssafy.backend;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import java.nio.charset.StandardCharsets;
import java.time.OffsetDateTime;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.transaction.annotation.Transactional;

/** 사이트 GAME START 1회용 코드: 로그인해야 받고, 한 번만 세션으로 바뀌며, 만료되면 안 된다. */
@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class LaunchCodeEndpointTests {
    @Autowired private MockMvc mockMvc;
    @Autowired private JdbcTemplate jdbc;

    @Test
    void codeBecomesGameSessionOnce() throws Exception {
        String bearer = new TestAccounts(mockMvc).bearer("코드주인");
        String code = code(bearer);

        String session = exchange(code, 200);
        String token = session.replaceAll("(?s).*\"token\":\"([^\"]+)\".*", "$1");
        mockMvc.perform(get("/auth/me").header("Authorization", "Bearer " + token))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.nickname").value("코드주인"));

        exchange(code, 401);
    }

    @Test
    void codeNeedsLoginAndExpires() throws Exception {
        mockMvc.perform(post("/auth/launch-code")).andExpect(status().isUnauthorized());

        String code = code(new TestAccounts(mockMvc).bearer("만료테스트"));
        jdbc.update("UPDATE launch_codes SET expires_at = ?", OffsetDateTime.now().minusMinutes(1));
        exchange(code, 401);
        exchange("not-a-real-code", 401);
    }

    private String code(String bearer) throws Exception {
        String body =
                mockMvc.perform(post("/auth/launch-code").header("Authorization", bearer))
                        .andExpect(status().isOk())
                        .andReturn()
                        .getResponse()
                        .getContentAsString(StandardCharsets.UTF_8);
        return body.replaceAll("(?s).*\"code\":\"([^\"]+)\".*", "$1");
    }

    private String exchange(String code, int expected) throws Exception {
        return mockMvc.perform(
                        post("/auth/launch-code/exchange")
                                .contentType(MediaType.APPLICATION_JSON)
                                .content("{\"code\":\"" + code + "\"}"))
                .andExpect(status().is(expected))
                .andReturn()
                .getResponse()
                .getContentAsString(StandardCharsets.UTF_8);
    }
}
