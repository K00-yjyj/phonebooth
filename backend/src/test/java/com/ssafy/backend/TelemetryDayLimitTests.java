package com.ssafy.backend;

import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import java.io.ByteArrayOutputStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Path;
import java.util.zip.GZIPOutputStream;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.web.servlet.MockMvc;

// 로그인 없이 받는 매치 로그는 하루 받은 양이 한도를 넘으면 더 받지 않는다.
@SpringBootTest
@AutoConfigureMockMvc
class TelemetryDayLimitTests {
    @TempDir static Path telemetryDir;

    @Autowired private MockMvc mockMvc;

    @DynamicPropertySource
    static void telemetryProperties(DynamicPropertyRegistry registry) {
        registry.add("app.telemetry.dir", telemetryDir::toString);
        registry.add("app.telemetry.min-free-bytes", () -> "0");
        registry.add("app.telemetry.matches-max-day-bytes", () -> "1");
    }

    @Test
    void uploadsStopAfterDailyLimit() throws Exception {
        ByteArrayOutputStream bytes = new ByteArrayOutputStream();
        try (GZIPOutputStream out = new GZIPOutputStream(bytes)) {
            out.write("{\"type\":\"match\"}\n".getBytes(StandardCharsets.UTF_8));
        }
        byte[] body = bytes.toByteArray();

        mockMvc.perform(
                        post("/telemetry/matches")
                                .contentType(MediaType.APPLICATION_OCTET_STREAM)
                                .content(body))
                .andExpect(status().isCreated());
        mockMvc.perform(
                        post("/telemetry/matches")
                                .contentType(MediaType.APPLICATION_OCTET_STREAM)
                                .content(body))
                .andExpect(status().isTooManyRequests());
    }
}
