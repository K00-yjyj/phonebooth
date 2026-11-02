package com.ssafy.backend;

import static org.hamcrest.Matchers.hasSize;
import static org.springframework.test.web.servlet.request.MockMvcRequestBuilders.get;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.jsonPath;
import static org.springframework.test.web.servlet.result.MockMvcResultMatchers.status;

import java.time.OffsetDateTime;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.webmvc.test.autoconfigure.AutoConfigureMockMvc;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.transaction.annotation.Transactional;

@SpringBootTest
@AutoConfigureMockMvc
@Transactional
class SiteEndpointTests {
    @Autowired private MockMvc mockMvc;
    @Autowired private JdbcTemplate jdbc;

    @Test
    void emptyDatabaseReturnsEmptyPagesAndHome() throws Exception {
        mockMvc.perform(get("/notices"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(0)))
                .andExpect(jsonPath("$.totalElements").value(0))
                .andExpect(jsonPath("$.totalPages").value(0));
        mockMvc.perform(get("/rankings"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(0)));
        mockMvc.perform(get("/home"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.notices", hasSize(0)))
                .andExpect(jsonPath("$.rankings", hasSize(0)));
    }

    @Test
    void noticesAreFilteredSortedAndPaginated() throws Exception {
        notice(1, "notice", "첫 공지", 1);
        notice(2, "update", "업데이트", 2);
        notice(3, "notice", "새 공지", 3);
        mockMvc.perform(get("/notices").param("type", "notice").param("size", "1"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(1)))
                .andExpect(jsonPath("$.items[0].id").value(3))
                .andExpect(jsonPath("$.items[0].content").doesNotExist())
                .andExpect(jsonPath("$.page").value(0))
                .andExpect(jsonPath("$.totalElements").value(2))
                .andExpect(jsonPath("$.totalPages").value(2));
        mockMvc.perform(
                        get("/notices")
                                .param("type", "notice")
                                .param("size", "1")
                                .param("page", "1"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items[0].id").value(1));
        mockMvc.perform(get("/notices"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(3)));
    }

    @Test
    void equalPublicationDatesHaveStableOrder() throws Exception {
        notice(1, "event", "이벤트 1", 1);
        notice(2, "event", "이벤트 2", 1);
        mockMvc.perform(get("/notices").param("type", "event"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items[0].id").value(2))
                .andExpect(jsonPath("$.items[1].id").value(1));
    }

    @Test
    void detailIncludesFullText() throws Exception {
        notice(1, "notice", "한글 공지", 1);
        mockMvc.perform(get("/notices/1"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.title").value("한글 공지"))
                .andExpect(jsonPath("$.content").value("첫 번째 줄\n두 번째 줄"));
    }

    @Test
    void futureNoticesAreNotPublishedInAnyEndpoint() throws Exception {
        jdbc.update(
                "INSERT INTO site_notices (id, type, title, content, published_at) VALUES (?, ?, ?, ?, ?)",
                99,
                "notice",
                "예약 공지",
                "아직 공개하지 않음",
                OffsetDateTime.now().plusDays(1));
        mockMvc.perform(get("/notices")).andExpect(jsonPath("$.totalElements").value(0));
        mockMvc.perform(get("/home")).andExpect(jsonPath("$.notices", hasSize(0)));
        mockMvc.perform(get("/notices/99")).andExpect(status().isNotFound());
    }

    @Test
    void unknownNoticeIsNotFound() throws Exception {
        mockMvc.perform(get("/notices/999"))
                .andExpect(status().isNotFound())
                .andExpect(jsonPath("$.detail").value("소식을 찾을 수 없습니다."));
    }

    @Test
    void rankingsKeepGlobalRanksAndTiesAcrossPages() throws Exception {
        player("a", "첫 번째", 7, 10);
        player("b", "두 번째", 7, 20);
        player("c", "세 번째", 3, 10);
        player("d", "아직 플레이 전", 0, 0);
        mockMvc.perform(get("/rankings").param("size", "2"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.totalElements").value(3))
                .andExpect(jsonPath("$.items[0].playerId").value("a"))
                .andExpect(jsonPath("$.items[0].rank").value(1))
                .andExpect(jsonPath("$.items[1].rank").value(1));
        mockMvc.perform(get("/rankings").param("size", "2").param("page", "1"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(1)))
                .andExpect(jsonPath("$.items[0].rank").value(3))
                .andExpect(jsonPath("$.items[0].nickname").value("세 번째"));
    }

    @Test
    void homeOnlyIncludesFiveLatestNoticesAndTopFivePlayers() throws Exception {
        for (int index = 1; index <= 7; index++) {
            notice(index, "notice", "공지 " + index, index);
            player("player-" + index, "작업자 " + index, index, 10);
        }
        mockMvc.perform(get("/home"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.notices", hasSize(5)))
                .andExpect(jsonPath("$.notices[0].id").value(7))
                .andExpect(jsonPath("$.notices[4].id").value(3))
                .andExpect(jsonPath("$.rankings", hasSize(5)))
                .andExpect(jsonPath("$.rankings[0].escapes").value(7));
    }

    @ParameterizedTest
    @ValueSource(
            strings = {
                "/notices?page=-1",
                "/notices?size=0",
                "/notices?size=51",
                "/notices?type=invalid",
                "/notices?page=abc",
                "/notices?page=2147483648",
                "/rankings?page=-1",
                "/rankings?size=100",
                "/notices/not-a-number"
            })
    void invalidRequestsReturnBadRequest(String path) throws Exception {
        mockMvc.perform(get(path)).andExpect(status().isBadRequest());
    }

    @Test
    void pagesBeyondEndAreEmpty() throws Exception {
        notice(1, "notice", "공지", 1);
        mockMvc.perform(get("/notices").param("page", "100"))
                .andExpect(status().isOk())
                .andExpect(jsonPath("$.items", hasSize(0)))
                .andExpect(jsonPath("$.totalElements").value(1));
    }

    private void notice(long id, String type, String title, int day) {
        jdbc.update(
                "INSERT INTO site_notices (id, type, title, content, published_at) VALUES (?, ?, ?, ?, ?)",
                id,
                type,
                title,
                "첫 번째 줄\n두 번째 줄",
                OffsetDateTime.parse("2026-01-01T12:00:00+09:00").plusDays(day));
    }

    // 랭킹에는 계정 플레이어만 보이므로 user_id를 붙인다(게스트는 user_id가 없다).
    private void player(String id, String nickname, int escapes, int matches) {
        jdbc.update(
                "INSERT INTO player_stats (player_id, user_id, nickname, escapes, matches)"
                        + " VALUES (?, ?, ?, ?, ?)",
                id,
                (long) id.hashCode(),
                nickname,
                escapes,
                matches);
    }
}
