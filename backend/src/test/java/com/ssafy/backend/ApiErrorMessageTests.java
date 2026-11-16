package com.ssafy.backend;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.delete;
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

// 프레임워크 오류도 사이트가 그대로 보여 줄 수 있는 한국어 detail로 내려간다.
@SpringBootTest
@AutoConfigureMockMvc
class ApiErrorMessageTests {
    @Autowired private MockMvc mockMvc;

    @Test
    void wrongPathValueIsKorean() throws Exception {
        mockMvc.perform(get("/board/posts/abc"))
                .andExpect(status().isBadRequest())
                .andExpect(jsonPath("$.detail").value("주소나 입력값의 형식이 올바르지 않습니다."));
        mockMvc.perform(get("/notices").param("page", "abc"))
                .andExpect(status().isBadRequest())
                .andExpect(jsonPath("$.detail").value("주소나 입력값의 형식이 올바르지 않습니다."));
    }

    @Test
    void unreadableBodyIsKorean() throws Exception {
        mockMvc.perform(post("/auth/login").contentType(MediaType.APPLICATION_JSON).content("{"))
                .andExpect(status().isBadRequest())
                .andExpect(jsonPath("$.detail").value("요청 내용을 읽지 못했습니다. 입력값을 확인해 주세요."));
    }

    @Test
    void unsupportedMethodAndUnknownPathAreKorean() throws Exception {
        mockMvc.perform(delete("/home"))
                .andExpect(status().isMethodNotAllowed())
                .andExpect(jsonPath("$.detail").value("지원하지 않는 요청입니다."));
        mockMvc.perform(get("/no-such-path"))
                .andExpect(status().isNotFound())
                .andExpect(jsonPath("$.detail").value("요청한 주소를 찾을 수 없습니다."));
    }

    @Test
    void controllerReasonIsKept() throws Exception {
        mockMvc.perform(get("/board/posts/999999"))
                .andExpect(status().isNotFound())
                .andExpect(jsonPath("$.detail").value("글을 찾을 수 없습니다."));
    }
}
