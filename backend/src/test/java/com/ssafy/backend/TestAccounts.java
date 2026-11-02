package com.ssafy.backend;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;

import java.util.HashMap;
import java.util.Map;
import org.springframework.http.MediaType;
import org.springframework.test.web.servlet.MockMvc;

/** 게임 결과 테스트용 계정. 닉네임마다 한 번 가입하고 세션 토큰(Authorization 헤더 값)을 돌려준다. */
final class TestAccounts {
    private final MockMvc mockMvc;
    private final Map<String, String> headers = new HashMap<>();
    private int next;

    TestAccounts(MockMvc mockMvc) {
        this.mockMvc = mockMvc;
    }

    String bearer(String nickname) throws Exception {
        String header = headers.get(nickname);
        if (header != null) {
            return header;
        }

        String body =
                mockMvc.perform(
                                post("/auth/signup")
                                        .contentType(MediaType.APPLICATION_JSON)
                                        .content(
                                                String.format(
                                                        "{\"email\":\"player%d@test.local\","
                                                                + "\"nickname\":\"%s\","
                                                                + "\"password\":\"password1234\"}",
                                                        next++, nickname)))
                        .andReturn()
                        .getResponse()
                        .getContentAsString(java.nio.charset.StandardCharsets.UTF_8);
        String token = body.replaceAll("(?s).*\"token\":\"([^\"]+)\".*", "$1");
        header = "Bearer " + token;
        headers.put(nickname, header);
        return header;
    }
}
