package com.ssafy.backend;

import static org.hamcrest.Matchers.startsWith;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import com.jayway.jsonpath.JsonPath;
import java.time.OffsetDateTime;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.ResultActions;
import org.springframework.transaction.annotation.Transactional;

@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class AuthEndpointTests {
    @Autowired private MockMvc mockMvc;
    @Autowired private JdbcTemplate jdbc;

    @Test
    void signupCreatesNonAdminSessionUsableForMeAndLogout() throws Exception {
        String body =
                signup("Player@Example.com", "탈출러", "password1")
                        .andExpect(status().isCreated())
                        .andExpect(jsonPath("$.token").isString())
                        .andExpect(jsonPath("$.user.nickname").value("탈출러"))
                        .andExpect(jsonPath("$.user.admin").value(false))
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        String token = JsonPath.read(body, "$.token");

        Boolean admin =
                jdbc.queryForObject(
                        "SELECT is_admin FROM users WHERE email = 'player@example.com'",
                        Boolean.class);
        assertEquals(Boolean.FALSE, admin);

        mockMvc.perform(get("/auth/me").header("Authorization", "Bearer " + token))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.nickname").value("탈출러"));
        mockMvc.perform(post("/auth/logout").header("Authorization", "Bearer " + token))
                .andExpect(status().isNoContent());
        mockMvc.perform(get("/auth/me").header("Authorization", "Bearer " + token))
                .andExpect(status().isUnauthorized());
    }

    @Test
    void loginAcceptsCorrectPasswordAndRejectsWrongOne() throws Exception {
        signup("a@example.com", "플레이어", "password1").andExpect(status().isCreated());
        login("A@example.com", "password1")
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.user.nickname").value("플레이어"));
        login("a@example.com", "wrong-pass")
                .andExpect(status().isUnauthorized())
                .andExpect(jsonPath("$.detail").value("이메일 또는 비밀번호가 올바르지 않습니다."));
        login("none@example.com", "password1").andExpect(status().isUnauthorized());
    }

    @Test
    void duplicateEmailOrNicknameIsRejected() throws Exception {
        signup("a@example.com", "플레이어", "password1").andExpect(status().isCreated());
        signup("A@example.com", "다른사람", "password1").andExpect(status().isConflict());
        signup("b@example.com", "플레이어", "password1").andExpect(status().isConflict());
    }

    @Test
    void invalidSignupInputIsRejected() throws Exception {
        signup("not-an-email", "플레이어", "password1").andExpect(status().isBadRequest());
        signup("a@example.com", "가", "password1").andExpect(status().isBadRequest());
        // 게임이 거절하는 문자와 보이지 않는 문자(관리자 흉내)는 받지 않는다.
        signup("a@example.com", "<b>굵게</b>", "password1").andExpect(status().isBadRequest());
        signup("a@example.com", "관리자\u200B", "password1").andExpect(status().isBadRequest());
        signup("a@example.com", "줄\\n바꿈", "password1")
                .andExpect(status().isBadRequest())
                .andExpect(jsonPath("$.detail").value(startsWith("닉네임에 쓸 수 없는")));
        signup("a@example.com", "플레이어", "short").andExpect(status().isBadRequest());
    }

    @Test
    void adminAccountIsCreatedAtStartup() throws Exception {
        login("admin@phonebooth.com", "test-admin-pass")
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.user.admin").value(true));
    }

    @Test
    void meWithoutTokenIsUnauthorized() throws Exception {
        mockMvc.perform(get("/auth/me")).andExpect(status().isUnauthorized());
    }

    @Test
    void usedSessionIsRenewedAndExpiredOnesAreCleanedUp() throws Exception {
        String body =
                signup("renew@example.com", "연장", "password1")
                        .andExpect(status().isCreated())
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        String token = JsonPath.read(body, "$.token");
        // 이틀 뒤 만료되는 세션을 쓰면 만료가 다시 30일 뒤로 밀린다.
        jdbc.update(
                "UPDATE user_sessions SET expires_at = ? WHERE user_id ="
                        + " (SELECT id FROM users WHERE email = 'renew@example.com')",
                OffsetDateTime.now().plusDays(2));
        mockMvc.perform(get("/auth/me").header("Authorization", "Bearer " + token))
                .andExpect(status().isOk());
        OffsetDateTime expires =
                jdbc.queryForObject(
                        "SELECT expires_at FROM user_sessions WHERE user_id ="
                                + " (SELECT id FROM users WHERE email = 'renew@example.com')",
                        OffsetDateTime.class);
        assertTrue(expires.isAfter(OffsetDateTime.now().plusDays(29)));

        // 만료된 세션은 다음 로그인 때 지워진다.
        jdbc.update(
                "UPDATE user_sessions SET expires_at = ? WHERE user_id ="
                        + " (SELECT id FROM users WHERE email = 'renew@example.com')",
                OffsetDateTime.now().minusDays(1));
        login("renew@example.com", "password1").andExpect(status().isOk());
        Integer expired =
                jdbc.queryForObject(
                        "SELECT COUNT(*) FROM user_sessions WHERE expires_at <= ?",
                        Integer.class,
                        OffsetDateTime.now());
        assertEquals(0, expired);
    }

    private ResultActions signup(String email, String nickname, String password) throws Exception {
        return mockMvc.perform(
                post("/auth/signup")
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(
                                """
                                {"email":"%s","nickname":"%s","password":"%s"}"""
                                        .formatted(email, nickname, password)));
    }

    private ResultActions login(String email, String password) throws Exception {
        return mockMvc.perform(
                post("/auth/login")
                        .contentType(MediaType.APPLICATION_JSON)
                        .content(
                                """
                                {"email":"%s","password":"%s"}"""
                                        .formatted(email, password)));
    }
}
