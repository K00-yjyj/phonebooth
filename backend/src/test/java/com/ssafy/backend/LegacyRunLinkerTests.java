package com.ssafy.backend;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNull;

import com.ssafy.backend.game.LegacyRunLinker;
import java.time.OffsetDateTime;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.transaction.annotation.Transactional;

/** 게임 ID 없는 옛 기록: 앞 단계를 클리어하고 곧바로 이어진 다음 단계만 한 게임으로 묶는다. */
@SpringBootTest
@Transactional
class LegacyRunLinkerTests {
    private static final OffsetDateTime T0 = OffsetDateTime.parse("2026-11-02T15:00:00+09:00");

    @Autowired private JdbcTemplate jdbc;
    @Autowired private LegacyRunLinker linker;

    @Test
    void consecutiveClearedStagesBecomeOneGame() {
        // 1단계 300초(15:05 끝, 클리어) → 2단계 300초(15:12 끝, 15:07 시작, 클리어) → 3단계(실패).
        result("m1", "a", 1, true, 300, 5);
        result("m1", "b", 1, true, 300, 5);
        result("m2", "a", 2, true, 300, 12);
        result("m2", "b", 2, false, 300, 12);
        result("m3", "a", 3, false, 240, 18);

        linker.link();

        assertEquals("m1", runOf("m1"));
        assertEquals("m1", runOf("m2"));
        assertEquals("m1", runOf("m3"));
    }

    @Test
    void unrelatedOrLateOrFailedStagesStayApart() {
        // 겹치는 사람 없음
        result("x1", "a", 1, true, 300, 5);
        result("x2", "z", 2, false, 300, 12);
        // 앞 단계 실패 뒤의 2단계
        result("y1", "c", 1, false, 300, 5);
        result("y2", "c", 2, false, 300, 12);
        // 앞 단계 끝나고 30분 뒤 시작한 2단계
        result("w1", "d", 1, true, 300, 5);
        result("w2", "d", 2, false, 300, 40);

        linker.link();

        assertNull(runOf("x2"));
        assertNull(runOf("y2"));
        assertNull(runOf("w2"));
    }

    @Test
    void rowsWithRunIdAreLeftAlone() {
        result("r1", "a", 1, true, 300, 5);
        jdbc.update("UPDATE game_results SET run_id = 'given-run-1' WHERE match_id = 'r1'");
        result("r2", "a", 2, false, 300, 12);

        linker.link();

        assertEquals("given-run-1", runOf("r1"));
        assertEquals("given-run-1", runOf("r2"));
    }

    private void result(
            String match, String player, int stage, boolean escaped, int seconds, int endMinute) {
        jdbc.update(
                "INSERT INTO game_results (match_id, player_id, escaped, difficulty, seconds,"
                        + " created_at) VALUES (?, ?, ?, ?, ?, ?)",
                match,
                player,
                escaped,
                stage,
                seconds,
                T0.plusMinutes(endMinute));
    }

    private String runOf(String match) {
        return jdbc.queryForObject(
                "SELECT MAX(run_id) FROM game_results WHERE match_id = ?", String.class, match);
    }
}
