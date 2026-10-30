package com.ssafy.backend;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.Arrays;
import java.util.List;
import java.util.stream.Stream;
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
import org.springframework.test.web.servlet.ResultActions;

@SpringBootTest
@AutoConfigureMockMvc
class TelemetryEndpointTests {
    @TempDir static Path telemetryDir;

    @Autowired private MockMvc mockMvc;

    @DynamicPropertySource
    static void telemetryProperties(DynamicPropertyRegistry registry) {
        registry.add("app.telemetry.dir", telemetryDir::toString);
        registry.add("app.telemetry.max-bytes", () -> "2048");
        registry.add("app.telemetry.min-free-bytes", () -> "0");
    }

    @Test
    void matchLogIsStoredAsGzipFile() throws Exception {
        byte[] body = gzip("{\"type\":\"match\",\"seed\":7}\n{\"type\":\"pos\",\"t\":500}\n");

        upload(body).andExpect(status().isCreated());

        List<Path> stored;
        try (Stream<Path> files = Files.walk(telemetryDir)) {
            stored = files.filter(path -> path.toString().endsWith(".jsonl.gz")).toList();
        }
        assertEquals(1, stored.size());
        assertTrue(Arrays.equals(body, Files.readAllBytes(stored.get(0))));
    }

    @Test
    void notGzipIsRejected() throws Exception {
        upload("{\"type\":\"match\"}".getBytes(StandardCharsets.UTF_8))
                .andExpect(status().isBadRequest());
    }

    @Test
    void gzipWithoutMatchHeaderIsRejected() throws Exception {
        upload(gzip("{\"type\":\"pos\"}\n")).andExpect(status().isBadRequest());
    }

    @Test
    void bodyOverLimitIsRejected() throws Exception {
        upload(new byte[4096]).andExpect(status().is(413));
    }

    private ResultActions upload(byte[] body) throws Exception {
        return mockMvc.perform(
                post("/telemetry/matches")
                        .contentType(MediaType.APPLICATION_OCTET_STREAM)
                        .content(body));
    }

    private static byte[] gzip(String text) throws IOException {
        ByteArrayOutputStream bytes = new ByteArrayOutputStream();
        try (GZIPOutputStream out = new GZIPOutputStream(bytes)) {
            out.write(text.getBytes(StandardCharsets.UTF_8));
        }
        return bytes.toByteArray();
    }
}
