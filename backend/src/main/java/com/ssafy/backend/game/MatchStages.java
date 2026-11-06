package com.ssafy.backend.game;

/**
 * 판(match_id)마다 사이트에 보일 단계. 1.0.9 이전 게임은 단계(difficulty)를 정의된 Levels 수(3)로 잘라 보냈으므로(S15P31E107-458
 * 전) 같은 게임(run_id) 안에서 몇 번째 판인지(시작 시각 순)와 보낸 값 중 큰 쪽을 쓴다. 단계를 안 보낸 옛 판은 NULL 그대로. schema.sql의
 * best_stage 다시 맞추기도 같은 식이다.
 */
final class MatchStages {
    static final String SQL =
            "(SELECT m.match_id, CASE WHEN m.difficulty IS NULL THEN NULL"
                    + " ELSE GREATEST(m.difficulty, CAST(m.ordinal AS INTEGER)) END AS stage"
                    + " FROM (SELECT match_id, MAX(difficulty) AS difficulty,"
                    + " DENSE_RANK() OVER (PARTITION BY COALESCE(run_id, match_id)"
                    + " ORDER BY MIN(created_at), match_id) AS ordinal"
                    + " FROM game_results GROUP BY COALESCE(run_id, match_id), match_id) m)";

    private MatchStages() {}
}
