package com.ssafy.backend.game;

import com.ssafy.backend.auth.AuthService;
import com.ssafy.backend.auth.AuthUser;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.time.OffsetDateTime;
import java.util.Optional;
import java.util.Set;
import java.util.regex.Pattern;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Service;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.TransactionDefinition;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.transaction.support.TransactionTemplate;
import org.springframework.web.server.ResponseStatusException;

// 게임이 판이 끝날 때 보낸 내 결과를 탈출 랭킹(player_stats)에 더한다. 플레이어 ID는 게임이 PC마다 한 번 만든 값이다.
// 로그인 없이 받으므로 완벽히 막을 수는 없다. 게임 키, 말이 안 되는 결과(미션을 다 못 했는데 탈출, 너무 짧은 판) 거절,
// 같은 플레이어의 짧은 간격 연속 제출 거절로 쉬운 조작을 막고, 뚫리면 game_results 원본으로 지우고 다시 계산한다.
@Service
public class GameResultService {
    private static final Pattern MATCH_ID = Pattern.compile("[A-Za-z0-9-]{8,64}");
    private static final Pattern PLAYER_ID = Pattern.compile("[A-Za-z0-9_-]{1,128}");

    // 게임 로비 닉네임 규칙(1~16자, 제어 문자·꺾쇠 없음)과 같다.
    private static final int NICKNAME_MAX = 16;

    // 선택 값의 상식적인 범위. 테스트로 정원을 늘려도 넘지 않게 넉넉히 잡았다.
    private static final int MAX_PLAYERS = 16;
    // 단계는 탈출할 때마다 끝없이 오르므로 상한은 조작만 거르는 수준으로 둔다.
    private static final int MAX_DIFFICULTY = 999;
    private static final int MAX_SECONDS = 24 * 60 * 60;
    private static final int MAX_MISSIONS = 100;
    private static final int MAX_HITS = 100;
    // 한 단계에서 걸을 수 있는 거리의 넉넉한 상한(m). 이보다 크면 순간이동 계산 오류로 본다.
    private static final int MAX_DISTANCE = 100_000;
    private static final Set<String> OUTCOMES = Set.of("escaped", "dead", "leftBehind");
    // 칭호 종류 이름(게임 RoundTitleKind). 모르는 이름도 저장하되 글자 수·문자만 제한한다.
    private static final Pattern TITLE = Pattern.compile("[A-Za-z]{1,40}");
    private static final int MAX_TITLES = 8;
    private static final Pattern VERSION = Pattern.compile("[A-Za-z0-9._+-]{1,32}");

    private final JdbcTemplate jdbc;
    private final byte[] resultKey;
    private final int minEscapeSeconds;
    private final int minIntervalSeconds;
    private final LegacyRunLinker legacyRuns;
    private final AuthService auth;
    // 같은 결과가 동시에 두 번 오면 한쪽 INSERT가 중복 키로 실패한다. PostgreSQL은 실패한 문장이 트랜잭션 전체를 깨서
    // 커밋이 500으로 끝나므로, 그런 INSERT는 savepoint(NESTED) 안에서 실행해 그 문장만 되돌린다.
    private final TransactionTemplate savepoint;

    public GameResultService(
            JdbcTemplate jdbc,
            LegacyRunLinker legacyRuns,
            AuthService auth,
            PlatformTransactionManager transactions,
            @Value("${app.game.result-key}") String resultKey,
            @Value("${app.game.min-escape-seconds}") int minEscapeSeconds,
            @Value("${app.game.min-result-interval-seconds}") int minIntervalSeconds) {
        this.jdbc = jdbc;
        this.legacyRuns = legacyRuns;
        this.auth = auth;
        this.savepoint = new TransactionTemplate(transactions);
        this.savepoint.setPropagationBehavior(TransactionDefinition.PROPAGATION_NESTED);
        this.resultKey = resultKey.getBytes(StandardCharsets.UTF_8);
        this.minEscapeSeconds = minEscapeSeconds;
        this.minIntervalSeconds = minIntervalSeconds;
    }

    // 처음 받은 결과면 true, 이미 반영한 판이면 false(게임이 다시 보내도 두 번 세지 않는다).
    @Transactional
    public boolean record(GameResultRequest request, String key, String authorization) {
        if (key == null
                || !MessageDigest.isEqual(resultKey, key.getBytes(StandardCharsets.UTF_8))) {
            throw new ResponseStatusException(HttpStatus.FORBIDDEN, "게임 키가 올바르지 않습니다.");
        }

        String sentNickname = validate(request);
        checkPlausible(request);

        // 로그인한 게임은 계정으로 쌓고 닉네임은 계정 닉네임을 쓴다. 로그인하지 않은 게스트는 PC ID로 원본에만 남긴다.
        Optional<AuthUser> user = auth.currentUser(authorization);
        Long userId = user.map(found -> Long.parseLong(found.id())).orElse(null);
        String playerId = user.map(found -> "user-" + found.id()).orElse(request.playerId());
        String nickname = user.map(AuthUser::nickname).orElse(sentNickname);
        Integer already =
                jdbc.queryForObject(
                        "SELECT COUNT(*) FROM game_results WHERE match_id = ? AND player_id = ?",
                        Integer.class,
                        request.matchId(),
                        playerId);
        if (already != null && already > 0) {
            return false;
        }

        if (minIntervalSeconds > 0) {
            Integer recent =
                    jdbc.queryForObject(
                            "SELECT COUNT(*) FROM game_results WHERE player_id = ? AND created_at > ?",
                            Integer.class,
                            playerId,
                            OffsetDateTime.now().minusSeconds(minIntervalSeconds));
            if (recent != null && recent > 0) {
                throw new ResponseStatusException(HttpStatus.TOO_MANY_REQUESTS, "결과를 너무 자주 보냈습니다.");
            }
        }

        try {
            insertResult(request, playerId, userId, nickname);
        } catch (DuplicateKeyException duplicate) {
            return false;
        }

        // 게스트는 랭킹 집계(player_stats)에 넣지 않는다.
        if (userId == null) {
            linkLegacyRun(request);
            return true;
        }

        addToStats(request, playerId, userId, nickname);
        linkLegacyRun(request);
        return true;
    }

    private void insertResult(
            GameResultRequest request, String playerId, Long userId, String nickname) {
        savepoint.executeWithoutResult(
                status ->
                        jdbc.update(
                                "INSERT INTO game_results (match_id, run_id, player_id, user_id, nickname,"
                                        + " host, escaped, outcome, players, difficulty, seconds,"
                                        + " missions_completed, missions_target, game_version,"
                                        + " missions_done, hits, survival_seconds, distance_m, call_seconds,"
                                        + " mimicked, chased, died_in_call, revived, revives, deaths, titles)"
                                        + " VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?,"
                                        + " ?, ?, ?, ?, ?, ?, ?)",
                                request.matchId(),
                                request.runId(),
                                playerId,
                                userId,
                                nickname,
                                request.host(),
                                request.escaped(),
                                request.outcome(),
                                request.players(),
                                request.difficulty(),
                                request.seconds(),
                                request.missionsCompleted(),
                                request.missionsTarget(),
                                request.version(),
                                request.missionsDone(),
                                request.hits(),
                                request.survivalSeconds(),
                                request.distance(),
                                request.callSeconds(),
                                request.mimicked(),
                                request.chased(),
                                request.diedInCall(),
                                request.revived(),
                                request.revives(),
                                request.deaths(),
                                request.titles() == null || request.titles().isEmpty()
                                        ? null
                                        : String.join(",", request.titles())));
    }

    private void addToStats(
            GameResultRequest request, String playerId, Long userId, String nickname) {
        int escapes = request.escaped() ? 1 : 0;

        // 단계(difficulty)를 플레이했다면 그 단계에 도달한 것이다. 랭킹은 최고 도달 단계가 우선이다.
        // 1.0.9 이전 게임은 단계를 3으로 잘라 보내므로 같은 게임의 몇 번째 판인지와 비교해 큰 쪽을 쓴다(MatchStages).
        int stage = request.difficulty() != null ? request.difficulty() : 0;
        if (request.runId() != null && request.difficulty() != null) {
            Integer rounds =
                    jdbc.queryForObject(
                            "SELECT COUNT(DISTINCT match_id) FROM game_results WHERE run_id = ?",
                            Integer.class,
                            request.runId());
            stage = Math.max(stage, rounds != null ? rounds : 0);
        }
        if (updateStats(playerId, nickname, escapes, stage) > 0) {
            return;
        }
        // 첫 판. 같은 계정의 다른 결과가 동시에 첫 줄을 넣었으면 중복 키가 나므로 그때는 더하기로 돌린다.
        try {
            int finalStage = stage;
            savepoint.executeWithoutResult(
                    status ->
                            jdbc.update(
                                    "INSERT INTO player_stats"
                                            + " (player_id, user_id, nickname, escapes, matches, best_stage)"
                                            + " VALUES (?, ?, ?, ?, 1, ?)",
                                    playerId,
                                    userId,
                                    nickname,
                                    escapes,
                                    finalStage));
        } catch (DuplicateKeyException createdMeanwhile) {
            updateStats(playerId, nickname, escapes, stage);
        }
    }

    private int updateStats(String playerId, String nickname, int escapes, int stage) {
        return jdbc.update(
                "UPDATE player_stats SET nickname = ?, matches = matches + 1,"
                        + " escapes = escapes + ?, best_stage = GREATEST(best_stage, ?)"
                        + " WHERE player_id = ?",
                nickname,
                escapes,
                stage,
                playerId);
    }

    // 게임 ID를 보내지 않는 1.0.6 이전 게임에서 온 다음 단계 결과는 앞 단계 판과 묶는다.
    private void linkLegacyRun(GameResultRequest request) {
        if (request.runId() == null && request.difficulty() != null && request.difficulty() >= 2) {
            legacyRuns.link();
        }
    }

    private static String validate(GameResultRequest request) {
        if (request.matchId() == null || !MATCH_ID.matcher(request.matchId()).matches()) {
            throw badRequest("판 ID가 올바르지 않습니다.");
        }
        if (request.runId() != null && !MATCH_ID.matcher(request.runId()).matches()) {
            throw badRequest("게임 ID가 올바르지 않습니다.");
        }
        if (request.playerId() == null || !PLAYER_ID.matcher(request.playerId()).matches()) {
            throw badRequest("플레이어 ID가 올바르지 않습니다.");
        }
        if (request.escaped() == null) {
            throw badRequest("탈출 여부가 없습니다.");
        }
        if (!inRange(request.players(), 1, MAX_PLAYERS)
                || !inRange(request.difficulty(), 0, MAX_DIFFICULTY)
                || !inRange(request.seconds(), 0, MAX_SECONDS)
                || !inRange(request.missionsCompleted(), 0, MAX_MISSIONS)
                || !inRange(request.missionsTarget(), 0, MAX_MISSIONS)) {
            throw badRequest("인원·난이도·판 길이·미션 수가 범위를 벗어났습니다.");
        }
        if (!inRange(request.missionsDone(), 0, MAX_MISSIONS)
                || !inRange(request.hits(), 0, MAX_HITS)
                || !inRange(request.survivalSeconds(), 0, MAX_SECONDS)
                || !inRange(request.distance(), 0, MAX_DISTANCE)
                || !inRange(request.callSeconds(), 0, MAX_SECONDS)) {
            throw badRequest("개인 미션 수·피격·생존 시간·이동 거리·통화 시간이 범위를 벗어났습니다.");
        }
        if (!inRange(request.mimicked(), 0, MAX_HITS)
                || !inRange(request.chased(), 0, MAX_HITS)
                || !inRange(request.revived(), 0, MAX_HITS)
                || !inRange(request.revives(), 0, MAX_HITS)
                || !inRange(request.deaths(), 0, MAX_HITS)) {
            throw badRequest("흉내·추격·부활·사망 횟수가 범위를 벗어났습니다.");
        }
        if (request.titles() != null) {
            if (request.titles().size() > MAX_TITLES
                    || request.titles().stream()
                            .anyMatch(title -> title == null || !TITLE.matcher(title).matches())) {
                throw badRequest("칭호 목록이 올바르지 않습니다.");
            }
        }
        if (request.outcome() != null && !OUTCOMES.contains(request.outcome())) {
            throw badRequest("결과 종류는 escaped, dead, leftBehind 중 하나여야 합니다.");
        }
        if (request.version() != null && !VERSION.matcher(request.version()).matches()) {
            throw badRequest("게임 버전이 올바르지 않습니다.");
        }

        String nickname = request.nickname() == null ? "" : request.nickname().strip();
        if (nickname.isEmpty()
                || nickname.length() > NICKNAME_MAX
                || nickname.chars()
                        .anyMatch(c -> Character.isISOControl(c) || c == '<' || c == '>')) {
            throw badRequest("닉네임은 1~16자이며 제어 문자·꺾쇠를 쓸 수 없습니다.");
        }
        return nickname;
    }

    // 정상 판에서는 생길 수 없는 결과를 거절한다. 탈출은 목표 미션을 모두 마쳐야 열리고 시간도 걸린다.
    private void checkPlausible(GameResultRequest request) {
        boolean escapedOutcome = "escaped".equals(request.outcome());
        if (request.outcome() != null && escapedOutcome != request.escaped()) {
            throw badRequest("탈출 여부와 결과 종류가 맞지 않습니다.");
        }
        if (!request.escaped()) {
            return;
        }
        if (request.missionsCompleted() == null
                || request.missionsTarget() == null
                || request.missionsTarget() < 1
                || request.missionsCompleted() < request.missionsTarget()) {
            throw badRequest("목표 미션을 마치지 않은 탈출입니다.");
        }
        if (request.seconds() == null || request.seconds() < minEscapeSeconds) {
            throw badRequest("탈출까지 걸린 시간이 너무 짧습니다.");
        }
    }

    private static boolean inRange(Integer value, int min, int max) {
        return value == null || (value >= min && value <= max);
    }

    private static ResponseStatusException badRequest(String message) {
        return new ResponseStatusException(HttpStatus.BAD_REQUEST, message);
    }
}
