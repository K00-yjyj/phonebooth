package com.ssafy.backend;

import static org.hamcrest.Matchers.hasSize;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.delete;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.multipart;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.put;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.content;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.header;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import com.jayway.jsonpath.JsonPath;
import java.awt.image.BufferedImage;
import java.io.ByteArrayOutputStream;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.Arrays;
import java.util.Base64;
import java.util.UUID;
import javax.imageio.ImageIO;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.HttpMethod;
import org.springframework.http.MediaType;
import org.springframework.mock.web.MockMultipartFile;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.ResultActions;
import org.springframework.test.web.servlet.request.AbstractMockHttpServletRequestBuilder;
import org.springframework.test.web.servlet.request.MockMultipartHttpServletRequestBuilder;
import org.springframework.transaction.annotation.Transactional;

@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class BoardEndpointTests {
    private static final String NOTICE =
            "{\"type\":\"notice\",\"title\":\"점검 안내\",\"content\":\"내일 점검합니다.\"}";
    private static final byte[] PNG =
            Base64.getDecoder()
                    .decode(
                            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aRuoAAAAASUVORK5CYII=");

    @Autowired private MockMvc mockMvc;

    @Value("${app.uploads.dir}")
    private String uploadsDir;

    @Test
    void memberWritesReadsEditsAndDeletesOwnPost() throws Exception {
        String token = signup("writer@example.com", "작성자");
        long id = createPost(token);

        mockMvc.perform(get("/board/posts"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(1)))
                .andExpect(jsonPath("$.items[0].authorNickname").value("작성자"))
                .andExpect(jsonPath("$.items[0].category").value("free"))
                .andExpect(jsonPath("$.items[0].imageUrl").doesNotExist())
                .andExpect(jsonPath("$.items[0].commentCount").value(0));
        send(form(HttpMethod.PUT, "/board/posts/" + id, "새 제목", "새 본문"), token)
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.title").value("새 제목"));
        send(delete("/board/posts/" + id), token, null).andExpect(status().isNoContent());
        mockMvc.perform(get("/board/posts/" + id)).andExpect(status().isNotFound());
    }

    @Test
    void writingRequiresLogin() throws Exception {
        send(form(HttpMethod.POST, "/board/posts", "제목", "본문"), null)
                .andExpect(status().isUnauthorized());
        send(post("/notices"), null, NOTICE).andExpect(status().isUnauthorized());
    }

    @Test
    void othersCannotEditOrDeleteButAdminCanDelete() throws Exception {
        String owner = signup("owner@example.com", "주인");
        String other = signup("other@example.com", "다른이");
        long id = createPost(owner);

        send(form(HttpMethod.PUT, "/board/posts/" + id, "제목", "본문"), other)
                .andExpect(status().isForbidden());
        send(delete("/board/posts/" + id), other, null).andExpect(status().isForbidden());
        send(form(HttpMethod.PUT, "/board/posts/" + id, "제목", "본문"), admin())
                .andExpect(status().isForbidden());
        send(delete("/board/posts/" + id), admin(), null).andExpect(status().isNoContent());
    }

    @Test
    void commentsFollowTheSameRules() throws Exception {
        String owner = signup("owner@example.com", "주인");
        String other = signup("other@example.com", "다른이");
        long postId = createPost(owner);

        String body =
                send(post("/board/posts/" + postId + "/comments"), other, "{\"content\":\"댓글\"}")
                        .andExpect(status().isCreated())
                        .andExpect(jsonPath("$.authorNickname").value("다른이"))
                        .andExpect(jsonPath("$.likeCount").value(0))
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        long commentId = ((Number) JsonPath.read(body, "$.id")).longValue();

        mockMvc.perform(get("/board/posts/" + postId))
                .andExpect(jsonPath("$.comments", hasSize(1)))
                .andExpect(jsonPath("$.comments[0].content").value("댓글"));
        send(put("/board/comments/" + commentId), owner, "{\"content\":\"바꿈\"}")
                .andExpect(status().isForbidden());
        send(put("/board/comments/" + commentId), other, "{\"content\":\"바꿈\"}")
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.content").value("바꿈"));
        send(delete("/board/comments/" + commentId), owner, null).andExpect(status().isForbidden());
        send(delete("/board/comments/" + commentId), admin(), null)
                .andExpect(status().isNoContent());
    }

    @Test
    void likesToggleOncePerMember() throws Exception {
        String owner = signup("owner@example.com", "주인");
        String other = signup("other@example.com", "다른이");
        long id = createPost(owner);

        send(put("/board/posts/" + id + "/like"), null, null).andExpect(status().isUnauthorized());
        send(put("/board/posts/" + id + "/like"), other, null)
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.likeCount").value(1))
                .andExpect(jsonPath("$.liked").value(true));
        send(put("/board/posts/" + id + "/like"), other, null)
                .andExpect(jsonPath("$.likeCount").value(1));
        send(put("/board/posts/" + id + "/like"), owner, null)
                .andExpect(jsonPath("$.likeCount").value(2));

        send(get("/board/posts/" + id), other, null)
                .andExpect(jsonPath("$.likeCount").value(2))
                .andExpect(jsonPath("$.liked").value(true));
        mockMvc.perform(get("/board/posts/" + id)).andExpect(jsonPath("$.liked").value(false));
        send(get("/board/posts"), owner, null)
                .andExpect(jsonPath("$.items[0].likeCount").value(2))
                .andExpect(jsonPath("$.items[0].liked").value(true));

        send(delete("/board/posts/" + id + "/like"), other, null)
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.likeCount").value(1))
                .andExpect(jsonPath("$.liked").value(false));
        send(put("/board/posts/999999/like"), other, null).andExpect(status().isNotFound());
    }

    @Test
    void commentLikesToggleOncePerMember() throws Exception {
        String owner = signup("owner@example.com", "주인");
        String other = signup("other@example.com", "다른이");
        long postId = createPost(owner);
        String body =
                send(post("/board/posts/" + postId + "/comments"), owner, "{\"content\":\"댓글\"}")
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        long commentId = ((Number) JsonPath.read(body, "$.id")).longValue();

        send(put("/board/comments/" + commentId + "/like"), null, null)
                .andExpect(status().isUnauthorized());
        send(put("/board/comments/" + commentId + "/like"), other, null)
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.likeCount").value(1))
                .andExpect(jsonPath("$.liked").value(true));
        send(put("/board/comments/" + commentId + "/like"), other, null)
                .andExpect(jsonPath("$.likeCount").value(1));
        send(get("/board/posts/" + postId), other, null)
                .andExpect(jsonPath("$.comments[0].likeCount").value(1))
                .andExpect(jsonPath("$.comments[0].liked").value(true));
        send(get("/board/posts/" + postId), owner, null)
                .andExpect(jsonPath("$.comments[0].liked").value(false));
        send(delete("/board/comments/" + commentId + "/like"), other, null)
                .andExpect(jsonPath("$.likeCount").value(0));
        send(put("/board/comments/999999/like"), other, null).andExpect(status().isNotFound());
    }

    @Test
    void postCanCarryAnImage() throws Exception {
        String token = signup("writer@example.com", "작성자");
        String body =
                send(form(HttpMethod.POST, "/board/posts", "제목", "본문").file(image("a.png")), token)
                        .andExpect(status().isCreated())
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        long id = ((Number) JsonPath.read(body, "$.id")).longValue();
        String imageUrl = JsonPath.read(body, "$.imageUrl");

        mockMvc.perform(get(imageUrl))
                .andExpect(status().isOk())
                .andExpect(header().string("Content-Type", "image/png"))
                .andExpect(content().bytes(PNG));

        // 이미지를 떼면 주소가 사라지고 파일도 더는 내려받을 수 없다.
        send(
                        form(HttpMethod.PUT, "/board/posts/" + id, "제목", "본문")
                                .param("removeImage", "true"),
                        token)
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.imageUrl").doesNotExist());
        mockMvc.perform(get("/board/posts/" + id + "/image")).andExpect(status().isNotFound());
    }

    @Test
    void galleryNeedsAnImageAndShowsUpByCategory() throws Exception {
        String token = signup("writer@example.com", "작성자");
        send(
                        form(HttpMethod.POST, "/board/posts", null, "설명")
                                .param("category", "screenshot")
                                .file(image("first.png"))
                                .file(image("second.png")),
                        token)
                .andExpect(status().isBadRequest());
        send(
                        form(HttpMethod.POST, "/board/posts", null, "설명")
                                .param("category", "screenshot"),
                        token)
                .andExpect(status().isBadRequest());
        send(
                        form(HttpMethod.POST, "/board/posts", null, "설명")
                                .param("category", "screenshot")
                                .file(
                                        new MockMultipartFile(
                                                "image", "a.txt", "text/plain", new byte[] {1})),
                        token)
                .andExpect(status().isBadRequest());
        send(
                        form(HttpMethod.POST, "/board/posts", null, "엘리베이터 앞에서 한 컷\n두 번째 줄")
                                .param("category", "screenshot")
                                .file(image("shot.png")),
                        token)
                .andExpect(status().isCreated())
                .andExpect(jsonPath("$.category").value("screenshot"))
                .andExpect(jsonPath("$.title").value("엘리베이터 앞에서 한 컷"))
                .andExpect(jsonPath("$.imageUrl").exists());
        createPost(token);

        mockMvc.perform(get("/board/posts")).andExpect(jsonPath("$.items", hasSize(1)));
        mockMvc.perform(get("/board/posts?category=gallery"))
                .andExpect(jsonPath("$.items", hasSize(1)))
                .andExpect(jsonPath("$.items[0].content").value("엘리베이터 앞에서 한 컷\n두 번째 줄"));
        mockMvc.perform(get("/board/posts?category=fanart"))
                .andExpect(jsonPath("$.items", hasSize(0)));
        mockMvc.perform(get("/board/posts?category=anything")).andExpect(status().isBadRequest());
    }

    @Test
    void inlineImagesUploadForMembersAndStayOutOfTheGallery() throws Exception {
        String token = signup("writer@example.com", "작성자");
        send(multipart("/board/images").file(image("a.png")), null)
                .andExpect(status().isUnauthorized());
        String body =
                send(multipart("/board/images").file(image("a.png")), token)
                        .andExpect(status().isCreated())
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        String url = JsonPath.read(body, "$.url");
        mockMvc.perform(get(url))
                .andExpect(status().isOk())
                .andExpect(header().string("Content-Type", "image/png"))
                .andExpect(content().bytes(PNG));
        mockMvc.perform(get("/board/images/..%2Fsecret.png")).andExpect(status().isNotFound());
        mockMvc.perform(get("/board/images/not-a-file.png")).andExpect(status().isNotFound());

        // 이미지가 든 자유게시판 글은 자유게시판에만 보이고 갤러리에는 나오지 않는다.
        send(
                        form(HttpMethod.POST, "/board/posts", "사진 글", "앞\n![](" + url + ")\n뒤")
                                .file(image("b.png")),
                        token)
                .andExpect(status().isCreated());
        mockMvc.perform(get("/board/posts")).andExpect(jsonPath("$.items", hasSize(1)));
        mockMvc.perform(get("/board/posts?category=gallery"))
                .andExpect(jsonPath("$.items", hasSize(0)));
    }

    @Test
    void fileDisguisedAsImageIsRejectedAndRealTypeIsKept() throws Exception {
        String token = signup("writer@example.com", "작성자");
        // 이름·형식만 png인 텍스트 파일.
        send(
                        multipart("/board/images")
                                .file(
                                        new MockMultipartFile(
                                                "image",
                                                "fake.png",
                                                "image/png",
                                                "hello".getBytes())),
                        token)
                .andExpect(status().isBadRequest());
        send(
                        multipart("/board/images")
                                .file(
                                        new MockMultipartFile(
                                                "image",
                                                "broken.png",
                                                "image/png",
                                                Arrays.copyOf(PNG, 33))),
                        token)
                .andExpect(status().isBadRequest());
        // 실제 JPEG를 png라고 올려도 바이트로 확인한 형식으로 저장한다.
        var output = new ByteArrayOutputStream();
        ImageIO.write(new BufferedImage(1, 1, BufferedImage.TYPE_INT_RGB), "jpg", output);
        byte[] jpeg = output.toByteArray();
        String body =
                send(
                                multipart("/board/images")
                                        .file(
                                                new MockMultipartFile(
                                                        "image", "a.png", "image/png", jpeg)),
                                token)
                        .andExpect(status().isCreated())
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        String url = JsonPath.read(body, "$.url");
        mockMvc.perform(get(url)).andExpect(header().string("Content-Type", "image/jpeg"));
    }

    @Test
    void legacyZipIsNotServedAsPng() throws Exception {
        String name = UUID.randomUUID() + ".png";
        Path file = Path.of(uploadsDir).resolve(name);
        Files.write(file, new byte[] {'P', 'K', 3, 4, 1, 2, 3});
        try {
            mockMvc.perform(get("/board/images/" + name)).andExpect(status().isNotFound());
        } finally {
            Files.deleteIfExists(file);
        }
    }

    @Test
    void contentAndCommentLengthCountLineBreaksAsOneCharacter() throws Exception {
        String token = signup("writer@example.com", "작성자");
        // 브라우저 form 전송은 줄바꿈을 \r\n으로 보낸다. 입력칸 기준 5000자면 통과해야 한다.
        String fullContent = "가\r\n".repeat(2500);
        send(form(HttpMethod.POST, "/board/posts", "제목", fullContent), token)
                .andExpect(status().isCreated());
        send(form(HttpMethod.POST, "/board/posts", "제목", "가".repeat(5001)), token)
                .andExpect(status().isBadRequest());
        send(
                        form(HttpMethod.POST, "/board/posts", null, "가".repeat(101))
                                .param("category", "screenshot")
                                .file(image("shot.png")),
                        token)
                .andExpect(status().isBadRequest());

        long id = createPost(token);
        send(post("/board/posts/" + id + "/comments"), token, comment("가\\r\\n".repeat(500)))
                .andExpect(status().isCreated());
        send(post("/board/posts/" + id + "/comments"), token, comment("가".repeat(1001)))
                .andExpect(status().isBadRequest());
    }

    @Test
    void largeImageIsDecodedWithSubsamplingAndBrokenOneIsStillRejected() throws Exception {
        String token = signup("large@example.com", "큰그림");
        // 384만 픽셀이면 2칸씩 건너뛰며 읽는다. 끝까지 읽으므로 뒤가 잘린 파일은 여전히 걸러진다.
        var picture = new BufferedImage(2400, 1600, BufferedImage.TYPE_INT_RGB);
        for (int y = 0; y < picture.getHeight(); y++) {
            for (int x = 0; x < picture.getWidth(); x++) {
                picture.setRGB(x, y, (x & 0xFF) << 16 | (y & 0xFF) << 8 | ((x + y) & 0xFF));
            }
        }
        var output = new ByteArrayOutputStream();
        ImageIO.write(picture, "png", output);
        byte[] png = output.toByteArray();

        send(
                        multipart("/board/images")
                                .file(new MockMultipartFile("image", "big.png", "image/png", png)),
                        token)
                .andExpect(status().isCreated());
        send(
                        multipart("/board/images")
                                .file(
                                        new MockMultipartFile(
                                                "image",
                                                "cut.png",
                                                "image/png",
                                                Arrays.copyOf(png, png.length / 2))),
                        token)
                .andExpect(status().isBadRequest());
    }

    @Test
    void postTakesAtMostTwentyInlineImages() throws Exception {
        String token = signup("writer@example.com", "작성자");
        String line = "![](/api/board/images/00000000-0000-0000-0000-000000000000.png)\n";
        String body =
                send(form(HttpMethod.POST, "/board/posts", "제목", line.repeat(20)), token)
                        .andExpect(status().isCreated())
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        long id = ((Number) JsonPath.read(body, "$.id")).longValue();
        send(form(HttpMethod.POST, "/board/posts", "제목", line.repeat(21)), token)
                .andExpect(status().isBadRequest());
        send(form(HttpMethod.PUT, "/board/posts/" + id, "제목", line.repeat(21)), token)
                .andExpect(status().isBadRequest());
    }

    private static String comment(String jsonEscapedContent) {
        return "{\"content\":\"" + jsonEscapedContent + "\"}";
    }

    @Test
    void emptyPostIsRejected() throws Exception {
        String token = signup("writer@example.com", "작성자");
        send(form(HttpMethod.POST, "/board/posts", " ", "본문"), token)
                .andExpect(status().isBadRequest());
    }

    @Test
    void onlyAdminWritesNotices() throws Exception {
        String member = signup("member@example.com", "회원");
        send(post("/notices"), member, NOTICE).andExpect(status().isForbidden());

        String body =
                send(post("/notices"), admin(), NOTICE)
                        .andExpect(status().isCreated())
                        .andExpect(jsonPath("$.title").value("점검 안내"))
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        long id = ((Number) JsonPath.read(body, "$.id")).longValue();
        mockMvc.perform(get("/notices")).andExpect(jsonPath("$.items[0].title").value("점검 안내"));

        send(put("/notices/" + id), member, NOTICE).andExpect(status().isForbidden());
        send(
                        put("/notices/" + id),
                        admin(),
                        "{\"type\":\"event\",\"title\":\"이벤트\",\"content\":\"내용\"}")
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.type").value("event"));
        send(delete("/notices/" + id), member, null).andExpect(status().isForbidden());
        send(delete("/notices/" + id), admin(), null).andExpect(status().isNoContent());
        mockMvc.perform(get("/notices/" + id)).andExpect(status().isNotFound());
    }

    private long createPost(String token) throws Exception {
        String body =
                send(form(HttpMethod.POST, "/board/posts", "제목", "본문"), token)
                        .andExpect(status().isCreated())
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        return ((Number) JsonPath.read(body, "$.id")).longValue();
    }

    private static MockMultipartHttpServletRequestBuilder form(
            HttpMethod method, String path, String title, String content) {
        var builder = multipart(method, path);
        if (title != null) {
            builder.param("title", title);
        }
        return builder.param("content", content);
    }

    private static MockMultipartFile image(String name) {
        return new MockMultipartFile("image", name, "image/png", PNG);
    }

    private String signup(String email, String nickname) throws Exception {
        String body =
                send(
                                post("/auth/signup"),
                                null,
                                "{\"email\":\"%s\",\"nickname\":\"%s\",\"password\":\"password1\"}"
                                        .formatted(email, nickname))
                        .andExpect(status().isCreated())
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        return JsonPath.read(body, "$.token");
    }

    private String admin() throws Exception {
        String body =
                send(
                                post("/auth/login"),
                                null,
                                "{\"email\":\"admin@phonebooth.com\",\"password\":\"test-admin-pass\"}")
                        .andExpect(status().isOk())
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        return JsonPath.read(body, "$.token");
    }

    private ResultActions send(AbstractMockHttpServletRequestBuilder<?> request, String token)
            throws Exception {
        return send(request, token, null);
    }

    private ResultActions send(
            AbstractMockHttpServletRequestBuilder<?> request, String token, String json)
            throws Exception {
        if (token != null) {
            request.header("Authorization", "Bearer " + token);
        }
        if (json != null) {
            request.contentType(MediaType.APPLICATION_JSON).content(json);
        }
        return mockMvc.perform(request);
    }
}
