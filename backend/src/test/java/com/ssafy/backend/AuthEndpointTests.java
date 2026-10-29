package com.ssafy.backend;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import com.jayway.jsonpath.JsonPath;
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
