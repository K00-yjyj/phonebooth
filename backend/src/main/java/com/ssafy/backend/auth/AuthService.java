package com.ssafy.backend.auth;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.SecureRandom;
import java.time.OffsetDateTime;
import java.util.Base64;
import java.util.HexFormat;
import java.util.Locale;
import java.util.Optional;
import java.util.regex.Pattern;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.core.RowMapper;
import org.springframework.security.crypto.bcrypt.BCryptPasswordEncoder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.server.ResponseStatusException;

@Service
@Transactional
public class AuthService {
    private static final Pattern EMAIL = Pattern.compile("[^@\\s]+@[^@\\s]+");
    private static final String BEARER = "Bearer ";
    private static final int SESSION_DAYS = 30;
    private static final int LAUNCH_CODE_MINUTES = 2;
    // BCrypt는 72바이트 뒤를 무시하므로 더 긴 비밀번호는 받지 않는다.
    private static final int PASSWORD_MAX_BYTES = 72;
    private static final RowMapper<AuthUser> USER =
            (row, index) ->
                    new AuthUser(
                            String.valueOf(row.getLong("id")),
                            row.getString("nickname"),
                            row.getBoolean("is_admin"));

    private final JdbcTemplate jdbc;
    private final BCryptPasswordEncoder encoder = new BCryptPasswordEncoder();
    private final SecureRandom random = new SecureRandom();

    public AuthService(JdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    public SessionResponse signup(String email, String nickname, String password) {
        String normalizedEmail = normalizeEmail(email);
        String trimmedNickname = nickname == null ? "" : nickname.strip();
        if (trimmedNickname.length() < 2 || trimmedNickname.length() > 12) {
            throw badRequest("닉네임은 2~12자로 입력해 주세요.");
        }
        if (trimmedNickname.codePoints().anyMatch(AuthService::forbiddenInNickname)) {
            throw badRequest("닉네임에 쓸 수 없는 문자(<, >, 줄바꿈·보이지 않는 문자)가 있습니다.");
        }
        validatePassword(password);
        if (exists("email", normalizedEmail)) {
            throw conflict("이미 가입된 이메일입니다.");
        }
        if (exists("nickname", trimmedNickname)) {
            throw conflict("이미 사용 중인 닉네임입니다.");
        }
        try {
            insertUser(normalizedEmail, trimmedNickname, password, false);
        } catch (DuplicateKeyException e) {
            throw conflict("이미 가입된 이메일 또는 닉네임입니다.");
        }
        return login(normalizedEmail, password);
    }

    // 게임 로비 규칙(LobbyRoster.IsValidNickname: 제어 문자·<·> 금지)과 같게 막고, 보이지 않는 서식 문자(폭 없는 공백,
    // 방향 바꿈)도 막는다. 계정 닉네임은 게임 결과에 그대로 쓰이고, "관리자"+폭 없는 공백 같은 흉내를 막아야 한다.
    private static boolean forbiddenInNickname(int codePoint) {
        int type = Character.getType(codePoint);
        return Character.isISOControl(codePoint)
                || type == Character.FORMAT
                || type == Character.LINE_SEPARATOR
                || type == Character.PARAGRAPH_SEPARATOR
                || codePoint == '<'
                || codePoint == '>';
    }

    public SessionResponse login(String email, String password) {
        record Account(AuthUser user, String passwordHash) {}
        var account =
                jdbc
                        .query(
                                "SELECT id, nickname, is_admin, password_hash FROM users"
                                        + " WHERE email = ?",
                                (row, index) ->
                                        new Account(
                                                USER.mapRow(row, index),
                                                row.getString("password_hash")),
                                email == null ? "" : email.strip().toLowerCase(Locale.ROOT))
                        .stream()
                        .findFirst()
                        .filter(
                                found ->
                                        password != null
                                                && encoder.matches(password, found.passwordHash()))
                        .orElseThrow(
                                () ->
                                        new ResponseStatusException(
                                                HttpStatus.UNAUTHORIZED,
                                                "이메일 또는 비밀번호가 올바르지 않습니다."));
        return newSession(account.user());
    }

    /**
     * 사이트 GAME START용 1회용 코드. 게임이 이 코드를 {@link #exchangeLaunchCode}로 세션 토큰으로 바꾼다. 주소창·명령줄에 남는 값이라
     * 짧게(LAUNCH_CODE_MINUTES) 살고 한 번 쓰면 지운다.
     */
    public String createLaunchCode(String authorization) {
        AuthUser user = requireUser(authorization);
        jdbc.update("DELETE FROM launch_codes WHERE expires_at <= ?", OffsetDateTime.now());
        String code = randomToken();
        jdbc.update(
                "INSERT INTO launch_codes (code_hash, user_id, expires_at) VALUES (?, ?, ?)",
                hash(code),
                Long.parseLong(user.id()),
                OffsetDateTime.now().plusMinutes(LAUNCH_CODE_MINUTES));
        return code;
    }

    public SessionResponse exchangeLaunchCode(String code) {
        String codeHash = hash(code == null ? "" : code);
        ResponseStatusException used =
                new ResponseStatusException(
                        HttpStatus.UNAUTHORIZED, "게임 실행 코드가 만료되었거나 이미 사용되었습니다.");
        AuthUser user =
                jdbc
                        .query(
                                "SELECT u.id, u.nickname, u.is_admin FROM launch_codes c"
                                        + " JOIN users u ON u.id = c.user_id"
                                        + " WHERE c.code_hash = ? AND c.expires_at > ?",
                                USER,
                                codeHash,
                                OffsetDateTime.now())
                        .stream()
                        .findFirst()
                        .orElseThrow(() -> used);
        // 같은 코드로 동시에 온 요청 중 실제로 지운 쪽만 세션을 받는다.
        if (jdbc.update("DELETE FROM launch_codes WHERE code_hash = ?", codeHash) == 0) {
            throw used;
        }
        return newSession(user);
    }

    private SessionResponse newSession(AuthUser user) {
        // 만료된 세션은 다시 쓰이지 않으므로 새로 만들 때 함께 지운다(따로 정리 작업이 없어 계속 쌓인다).
        jdbc.update("DELETE FROM user_sessions WHERE expires_at <= ?", OffsetDateTime.now());
        String token = randomToken();
        // 토큰 원문은 응답으로만 주고 DB에는 해시만 둔다.
        jdbc.update(
                "INSERT INTO user_sessions (token_hash, user_id, expires_at) VALUES (?, ?, ?)",
                hash(token),
                Long.parseLong(user.id()),
                OffsetDateTime.now().plusDays(SESSION_DAYS));
        return new SessionResponse(token, user);
    }

    private String randomToken() {
        byte[] bytes = new byte[32];
        random.nextBytes(bytes);
        return Base64.getUrlEncoder().withoutPadding().encodeToString(bytes);
    }

    /**
     * Authorization 헤더(Bearer 토큰)의 사용자. 없거나 만료되면 비어 있다. 쓰고 있는 세션은 하루에 한 번 만료를 SESSION_DAYS 뒤로 미룬다.
     * 게임은 시작할 때만 토큰을 확인하고 결과 전송이 401이어도 다시 보내지 않으므로, 계속 플레이하는 사람의 토큰이 도중에 만료돼 결과가 게스트로 쌓이지 않게 한다.
     */
    public Optional<AuthUser> currentUser(String authorization) {
        String token = bearerToken(authorization);
        if (token == null) {
            return Optional.empty();
        }
        String tokenHash = hash(token);
        OffsetDateTime now = OffsetDateTime.now();
        Optional<AuthUser> user =
                jdbc
                        .query(
                                "SELECT u.id, u.nickname, u.is_admin FROM user_sessions s"
                                        + " JOIN users u ON u.id = s.user_id"
                                        + " WHERE s.token_hash = ? AND s.expires_at > ?",
                                USER,
                                tokenHash,
                                now)
                        .stream()
                        .findFirst();
        if (user.isPresent()) {
            jdbc.update(
                    "UPDATE user_sessions SET expires_at = ? WHERE token_hash = ? AND expires_at < ?",
                    now.plusDays(SESSION_DAYS),
                    tokenHash,
                    now.plusDays(SESSION_DAYS - 1));
        }
        return user;
    }

    public AuthUser requireUser(String authorization) {
        return currentUser(authorization)
                .orElseThrow(
                        () -> new ResponseStatusException(HttpStatus.UNAUTHORIZED, "로그인이 필요합니다."));
    }

    public AuthUser requireAdmin(String authorization) {
        AuthUser user = requireUser(authorization);
        if (!user.admin()) {
            throw new ResponseStatusException(HttpStatus.FORBIDDEN, "관리자만 할 수 있습니다.");
        }
        return user;
    }

    public void logout(String authorization) {
        String token = bearerToken(authorization);
        if (token != null) {
            jdbc.update("DELETE FROM user_sessions WHERE token_hash = ?", hash(token));
        }
    }

    /** 관리자 계정이 없을 때만 만든다. 이미 있으면 비밀번호·권한을 건드리지 않는다. */
    public boolean createAdminIfMissing(String email, String password) {
        String normalizedEmail = normalizeEmail(email);
        if (exists("email", normalizedEmail)) {
            return false;
        }
        validatePassword(password);
        insertUser(normalizedEmail, "관리자", password, true);
        return true;
    }

    private void insertUser(String email, String nickname, String password, boolean admin) {
        jdbc.update(
                "INSERT INTO users (email, nickname, password_hash, is_admin) VALUES (?, ?, ?, ?)",
                email,
                nickname,
                encoder.encode(password),
                admin);
    }

    private boolean exists(String column, String value) {
        Long count =
                jdbc.queryForObject(
                        "SELECT COUNT(*) FROM users WHERE " + column + " = ?", Long.class, value);
        return count != null && count > 0;
    }

    private static String normalizeEmail(String email) {
        String normalized = email == null ? "" : email.strip().toLowerCase(Locale.ROOT);
        if (normalized.length() > 254 || !EMAIL.matcher(normalized).matches()) {
            throw badRequest("올바른 이메일을 입력해 주세요.");
        }
        return normalized;
    }

    private static void validatePassword(String password) {
        if (password == null
                || password.length() < 8
                || password.getBytes(StandardCharsets.UTF_8).length > PASSWORD_MAX_BYTES) {
            throw badRequest("비밀번호는 8자 이상, 72바이트 이하로 입력해 주세요.");
        }
    }

    private static String bearerToken(String header) {
        return header != null && header.startsWith(BEARER)
                ? header.substring(BEARER.length())
                : null;
    }

    private static String hash(String token) {
        try {
            return HexFormat.of()
                    .formatHex(
                            MessageDigest.getInstance("SHA-256")
                                    .digest(token.getBytes(StandardCharsets.UTF_8)));
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    private static ResponseStatusException badRequest(String message) {
        return new ResponseStatusException(HttpStatus.BAD_REQUEST, message);
    }

    private static ResponseStatusException conflict(String message) {
        return new ResponseStatusException(HttpStatus.CONFLICT, message);
    }
}
