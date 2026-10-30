package com.ssafy.backend;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.test.web.servlet.MockMvc;

/** 게임 exe가 시작할 때 확인하는 베타 열림 상태. 기본은 열림이다. */
@SpringBootTest
@AutoConfigureMockMvc
class GameEndpointTests {

    @Autowired private MockMvc mockMvc;

    @Test
    void statusIsOpenByDefault() throws Exception {
        mockMvc.perform(get("/game/status"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.open").value(true));
    }
}
