package com.ssafy.backend.game;

import java.util.Set;
import java.util.regex.Pattern;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.server.ResponseStatusException;

// 게임이 판이 끝날 때 보낸 내 결과를 탈출 랭킹(player_stats)에 더한다.
// 로그인 없이 받으므로 같은 판·같은 플레이어 중복과 형식만 막는다. 플레이어 ID는 Unity 익명 로그인 PlayerId다.
@Service
public class GameResultService {
    private static final Pattern MATCH_ID = Pattern.compile("[A-Za-z0-9-]{8,64}");
    private static final Pattern PLAYER_ID = Pattern.compile("[A-Za-z0-9_-]{1,128}");

    // 게임 로비 닉네임 규칙(1~16자, 제어 문자·꺾쇠 없음)과 같다.
    private static final int NICKNAME_MAX = 16;

    // 선택 값의 상식적인 범위. 테스트로 정원을 늘려도 넘지 않게 넉넉히 잡았다.
    private static final int MAX_PLAYERS = 16;
    private static final int MAX_DIFFICULTY = 9;
    private static final int MAX_SECONDS = 24 * 60 * 60;
    private static final int MAX_MISSIONS = 100;
    private static final Set<String> OUTCOMES = Set.of("escaped", "dead", "leftBehind");
    private static final Pattern VERSION = Pattern.compile("[A-Za-z0-9._+-]{1,32}");

    private final JdbcTemplate jdbc;

    public GameResultService(JdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    // 처음 받은 결과면 true, 이미 반영한 판이면 false(게임이 다시 보내도 두 번 세지 않는다).
    @Transactional
    public boolean record(GameResultRequest request) {
        String nickname = validate(request);
        try {
            jdbc.update(
                    "INSERT INTO game_results (match_id, player_id, escaped, outcome, players,"
                            + " difficulty, seconds, missions_completed, missions_target,"
                            + " game_version) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
                    request.matchId(),
                    request.playerId(),
                    request.escaped(),
                    request.outcome(),
                    request.players(),
                    request.difficulty(),
                    request.seconds(),
                    request.missionsCompleted(),
                    request.missionsTarget(),
                    request.version());
        } catch (DuplicateKeyException duplicate) {
            return false;
        }

        int escapes = request.escaped() ? 1 : 0;
        int updated =
                jdbc.update(
                        "UPDATE player_stats SET nickname = ?, matches = matches + 1,"
                                + " escapes = escapes + ? WHERE player_id = ?",
                        nickname,
                        escapes,
                        request.playerId());
        if (updated == 0) {
            jdbc.update(
                    "INSERT INTO player_stats (player_id, nickname, escapes, matches)"
                            + " VALUES (?, ?, ?, 1)",
                    request.playerId(),
                    nickname,
                    escapes);
        }
        return true;
    }

    private static String validate(GameResultRequest request) {
        if (request.matchId() == null || !MATCH_ID.matcher(request.matchId()).matches()) {
            throw badRequest("판 ID가 올바르지 않습니다.");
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

    private static boolean inRange(Integer value, int min, int max) {
        return value == null || (value >= min && value <= max);
    }

    private static ResponseStatusException badRequest(String message) {
        return new ResponseStatusException(HttpStatus.BAD_REQUEST, message);
    }
}
