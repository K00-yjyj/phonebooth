package com.ssafy.backend.game;

import java.time.Duration;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.HashSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.ApplicationArguments;
import org.springframework.boot.ApplicationRunner;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

// 게임 ID(run_id)를 보내지 않던 1.0.6 이전 기록의 이어진 단계를 한 게임으로 묶는다.
// 다음 단계 판이 시작되기 직전(GAP 안)에 끝난 앞 단계 클리어 판 중 같은 플레이어가 겹치는 가장 가까운 판을 앞 단계로 본다.
// 묶인 판들의 run_id는 첫 판의 match_id다. 백엔드 시작 때와 게임 ID 없는 결과를 받을 때 돈다.
@Component
public class LegacyRunLinker implements ApplicationRunner {
    private static final Logger LOG = LoggerFactory.getLogger(LegacyRunLinker.class);

    // 앞 단계 결과 화면 → 다음 단계 시작 사이 여유. 결과 화면·방장 선택·씬 불러오기가 들어간다.
    private static final Duration GAP = Duration.ofMinutes(15);

    private final JdbcTemplate jdbc;

    public LegacyRunLinker(JdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    @Override
    public void run(ApplicationArguments args) {
        int linked = link();
        if (linked > 0) {
            LOG.info("게임 ID 없는 기록 {}판을 이어진 게임으로 묶었습니다.", linked);
        }
    }

    // 새로 run_id를 채운 판 수.
    @Transactional
    public int link() {
        Map<String, Match> matches = new LinkedHashMap<>();
        jdbc.query(
                "SELECT match_id, run_id, player_id, escaped, difficulty, seconds, created_at"
                        + " FROM game_results ORDER BY created_at, match_id",
                (row) -> {
                    Match match = matches.computeIfAbsent(row.getString("match_id"), Match::new);
                    match.runId = match.runId != null ? match.runId : row.getString("run_id");
                    match.players.add(row.getString("player_id"));
                    match.cleared |= row.getBoolean("escaped");
                    match.stage = max(match.stage, (Integer) row.getObject("difficulty"));
                    match.seconds = max(match.seconds, (Integer) row.getObject("seconds"));
                    OffsetDateTime at = row.getObject("created_at", OffsetDateTime.class);
                    match.endedAt =
                            match.endedAt == null || at.isBefore(match.endedAt)
                                    ? at
                                    : match.endedAt;
                });

        Map<Match, Match> previous = new HashMap<>();
        Set<Match> taken = new HashSet<>();
        for (Match next : matches.values()) {
            if (next.runId != null || next.stage == null || next.stage < 2) {
                continue;
            }

            OffsetDateTime start =
                    next.endedAt.minusSeconds(next.seconds != null ? next.seconds : 0);
            Match best = null;
            for (Match before : matches.values()) {
                boolean fits =
                        before != next
                                && !taken.contains(before)
                                && before.cleared
                                && before.stage != null
                                && before.stage == next.stage - 1
                                && !before.endedAt.isAfter(start.plusMinutes(1))
                                && Duration.between(before.endedAt, start).compareTo(GAP) <= 0
                                && overlaps(before.players, next.players);
                if (fits && (best == null || before.endedAt.isAfter(best.endedAt))) {
                    best = before;
                }
            }
            if (best != null) {
                previous.put(next, best);
                taken.add(best);
            }
        }

        int linked = 0;
        for (Match next : previous.keySet()) {
            List<Match> chain = new ArrayList<>();
            Match cursor = next;
            while (cursor != null) {
                chain.add(0, cursor);
                cursor = previous.get(cursor);
            }

            String runId = chain.get(0).runId != null ? chain.get(0).runId : chain.get(0).id;
            for (Match match : chain) {
                if (match.runId == null) {
                    linked +=
                            jdbc.update(
                                                    "UPDATE game_results SET run_id = ?"
                                                            + " WHERE match_id = ? AND run_id IS NULL",
                                                    runId,
                                                    match.id)
                                            > 0
                                    ? 1
                                    : 0;
                    match.runId = runId;
                }
            }
        }
        return linked;
    }

    private static boolean overlaps(Set<String> first, Set<String> second) {
        for (String player : first) {
            if (second.contains(player)) {
                return true;
            }
        }
        return false;
    }

    private static Integer max(Integer current, Integer value) {
        if (value == null) {
            return current;
        }
        return current == null ? value : Math.max(current, value);
    }

    private static final class Match {
        final String id;
        final Set<String> players = new HashSet<>();
        String runId;
        boolean cleared;
        Integer stage;
        Integer seconds;
        OffsetDateTime endedAt;

        Match(String id) {
            this.id = id;
        }
    }
}
