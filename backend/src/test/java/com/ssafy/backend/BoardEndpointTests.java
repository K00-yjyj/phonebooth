package com.ssafy.backend;

import static org.hamcrest.Matchers.hasSize;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.delete;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.post;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.put;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import com.jayway.jsonpath.JsonPath;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.http.MediaType;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.ResultActions;
import org.springframework.test.web.servlet.request.MockHttpServletRequestBuilder;
import org.springframework.transaction.annotation.Transactional;

@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class BoardEndpointTests {
    private static final String POST = "{\"title\":\"제목\",\"content\":\"본문\"}";
    private static final String NOTICE =
            "{\"type\":\"notice\",\"title\":\"점검 안내\",\"content\":\"내일 점검합니다.\"}";

    @Autowired private MockMvc mockMvc;

    @Test
    void memberWritesReadsEditsAndDeletesOwnPost() throws Exception {
        String token = signup("writer@example.com", "작성자");
        long id = createPost(token);

        mockMvc.perform(get("/board/posts"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(1)))
                .andExpect(jsonPath("$.items[0].authorNickname").value("작성자"))
                .andExpect(jsonPath("$.items[0].commentCount").value(0));
        send(put("/board/posts/" + id), token, "{\"title\":\"새 제목\",\"content\":\"새 본문\"}")
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.title").value("새 제목"));
        send(delete("/board/posts/" + id), token, null).andExpect(status().isNoContent());
        mockMvc.perform(get("/board/posts/" + id)).andExpect(status().isNotFound());
    }

    @Test
    void writingRequiresLogin() throws Exception {
        send(post("/board/posts"), null, POST).andExpect(status().isUnauthorized());
        send(post("/notices"), null, NOTICE).andExpect(status().isUnauthorized());
    }

    @Test
    void othersCannotEditOrDeleteButAdminCanDelete() throws Exception {
        String owner = signup("owner@example.com", "주인");
        String other = signup("other@example.com", "다른이");
        long id = createPost(owner);

        send(put("/board/posts/" + id), other, POST).andExpect(status().isForbidden());
        send(delete("/board/posts/" + id), other, null).andExpect(status().isForbidden());
        send(put("/board/posts/" + id), admin(), POST).andExpect(status().isForbidden());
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
    void emptyPostIsRejected() throws Exception {
        String token = signup("writer@example.com", "작성자");
        send(post("/board/posts"), token, "{\"title\":\" \",\"content\":\"본문\"}")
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
                send(post("/board/posts"), token, POST)
                        .andExpect(status().isCreated())
                        .andReturn()
                        .getResponse()
                        .getContentAsString();
        return ((Number) JsonPath.read(body, "$.id")).longValue();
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

    private ResultActions send(MockHttpServletRequestBuilder request, String token, String json)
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
