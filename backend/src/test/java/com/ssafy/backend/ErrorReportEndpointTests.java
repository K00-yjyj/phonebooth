package com.ssafy.backend;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.List;
import java.util.stream.Stream;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.ResultActions;

@SpringBootTest
@AutoConfigureMockMvc
class ErrorReportEndpointTests {
    @TempDir static Path telemetryDir;

    @Autowired private MockMvc mockMvc;

    @DynamicPropertySource
    static void telemetryProperties(DynamicPropertyRegistry registry) {
        registry.add("app.telemetry.dir", telemetryDir::toString);
        registry.add("app.telemetry.errors-max-bytes", () -> "4096");
    }

    @Test
    void reportsAreAppendedOnePerLineWithReceivedTime() throws Exception {
        report(
                        "{\"kind\":\"connect\",\"message\":\"코드가 틀렸습니다\\n둘째 줄\","
                                + "\"stack\":\"at A()\",\"version\":\"1.0.11\",\"os\":\"Windows 11\","
                                + "\"scene\":\"opening\",\"role\":\"offline\",\"launchId\":\"abc\","
                                + "\"uptime\":12,\"breadcrumbs\":\"Log: a\\nWarning: b\"}")
                .andExpect(status().isCreated());
        report(
                        "{\"kind\":\"connected\",\"message\":\"host\",\"protocol\":\"WSS\","
                                + "\"region\":\"asia-northeast1\",\"seconds\":4,\"rtt\":39}")
                .andExpect(status().isCreated());

        List<Path> stored;
        try (Stream<Path> files = Files.walk(telemetryDir.resolve("errors"))) {
            stored = files.filter(path -> path.toString().endsWith(".jsonl")).toList();
        }
        assertEquals(1, stored.size());
        List<String> lines = Files.readAllLines(stored.get(0), StandardCharsets.UTF_8);
        assertEquals(2, lines.size());
        assertTrue(lines.get(0).contains("\"receivedAt\":"));
        assertTrue(lines.get(0).contains("\"kind\":\"connect\""));
        assertTrue(lines.get(0).contains("코드가 틀렸습니다\\n둘째 줄"));
        assertTrue(lines.get(0).contains("\"breadcrumbs\":\"Log: a\\nWarning: b\""));
        assertTrue(lines.get(1).contains("\"kind\":\"connected\""));
        assertTrue(lines.get(1).contains("\"protocol\":\"WSS\""));
        assertTrue(lines.get(1).contains("\"rtt\":39"));
    }

    @Test
    void negativeRttIsRejected() throws Exception {
        report("{\"kind\":\"disconnect\",\"message\":\"x\",\"rtt\":-1}")
                .andExpect(status().isBadRequest());
    }

    @Test
    void missingKindOrMessageIsRejected() throws Exception {
        report("{\"message\":\"x\"}").andExpect(status().isBadRequest());
        report("{\"kind\":\"exception\"}").andExpect(status().isBadRequest());
    }

    @Test
    void tooLongMessageIsRejected() throws Exception {
        report("{\"kind\":\"exception\",\"message\":\"" + "x".repeat(2001) + "\"}")
                .andExpect(status().isBadRequest());
    }

    @Test
    void notJsonIsRejected() throws Exception {
        report("exception: boom").andExpect(status().isBadRequest());
        // JSON null 본문도 500이 아니라 400이다.
        report("null").andExpect(status().isBadRequest());
    }

    @Test
    void bodyOverLimitIsRejected() throws Exception {
        report("{\"kind\":\"exception\",\"message\":\"" + "x".repeat(5000) + "\"}")
                .andExpect(status().is(413));
    }

    private ResultActions report(String json) throws Exception {
        return mockMvc.perform(
                post("/telemetry/errors").contentType(MediaType.APPLICATION_JSON).content(json));
    }
}
