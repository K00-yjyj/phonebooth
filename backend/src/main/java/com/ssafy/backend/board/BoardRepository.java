package com.ssafy.backend.board;

import com.ssafy.backend.site.PageResponse;
import java.sql.PreparedStatement;
import java.sql.ResultSet;
import java.sql.SQLException;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Optional;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.core.RowMapper;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.stereotype.Repository;
import org.springframework.transaction.annotation.Transactional;

@Repository
@Transactional
public class BoardRepository {
    /** 좋아요 대상. 컬럼 이름은 board_likes의 post_id·comment_id다. */
    public enum LikeTarget {
        POST("post_id"),
        COMMENT("comment_id");

        final String column;

        LikeTarget(String column) {
            this.column = column;
        }
    }

    /** 저장된 이미지 파일명과 형식. */
    public record StoredImage(String name, String type) {}

    // 좋아요 수와 viewer의 좋아요 여부. 첫 ? 는 viewer id이며 비로그인은 -1로 넘겨 liked가 false다.
    private static final String POST_LIKE_COLUMNS =
            " (SELECT COUNT(*) FROM board_likes l WHERE l.post_id = p.id) AS like_count,"
                    + " EXISTS (SELECT 1 FROM board_likes l"
                    + " WHERE l.post_id = p.id AND l.user_id = ?) AS liked";
    private static final String COMMENT_LIKE_COLUMNS =
            " (SELECT COUNT(*) FROM board_likes l WHERE l.comment_id = c.id) AS like_count,"
                    + " EXISTS (SELECT 1 FROM board_likes l"
                    + " WHERE l.comment_id = c.id AND l.user_id = ?) AS liked";
    private static final String COMMENT_SELECT =
            "SELECT c.id, c.content, c.user_id, u.nickname, c.created_at,"
                    + COMMENT_LIKE_COLUMNS
                    + " FROM board_comments c JOIN users u ON u.id = c.user_id";
    private static final String POST_SELECT =
            "SELECT p.id, p.category, p.title, p.content, p.user_id, u.nickname, p.image_name,"
                    + " p.created_at, p.updated_at,"
                    + " (SELECT COUNT(*) FROM board_comments c WHERE c.post_id = p.id)"
                    + " AS comment_count,"
                    + POST_LIKE_COLUMNS
                    + " FROM board_posts p JOIN users u ON u.id = p.user_id";
    private static final RowMapper<Comment> COMMENT =
            (row, index) ->
                    new Comment(
                            row.getLong("id"),
                            row.getString("content"),
                            String.valueOf(row.getLong("user_id")),
                            row.getString("nickname"),
                            row.getLong("like_count"),
                            row.getBoolean("liked"),
                            row.getObject("created_at", OffsetDateTime.class));
    private static final RowMapper<PostSummary> SUMMARY =
            (row, index) ->
                    new PostSummary(
                            row.getLong("id"),
                            row.getString("category"),
                            row.getString("title"),
                            row.getString("content"),
                            String.valueOf(row.getLong("user_id")),
                            row.getString("nickname"),
                            imageUrl(row),
                            row.getLong("comment_count"),
                            row.getLong("like_count"),
                            row.getBoolean("liked"),
                            row.getObject("created_at", OffsetDateTime.class));

    private final JdbcTemplate jdbc;

    public BoardRepository(JdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    @Transactional(readOnly = true)
    public PageResponse<PostSummary> posts(
            List<String> categories, int page, int size, Long viewerId) {
        String in = String.join(", ", Collections.nCopies(categories.size(), "?"));
        long count =
                jdbc.queryForObject(
                        "SELECT COUNT(*) FROM board_posts WHERE category IN (" + in + ")",
                        Long.class,
                        categories.toArray());
        var params = new ArrayList<>();
        params.add(viewerParam(viewerId));
        params.addAll(categories);
        params.add(size);
        params.add((long) page * size);
        var items =
                jdbc.query(
                        POST_SELECT
                                + " WHERE p.category IN ("
                                + in
                                + ") ORDER BY p.id DESC LIMIT ? OFFSET ?",
                        SUMMARY,
                        params.toArray());
        return PageResponse.of(items, page, size, count);
    }

    @Transactional(readOnly = true)
    public Optional<PostDetail> post(long id, Long viewerId) {
        var comments =
                jdbc.query(
                        COMMENT_SELECT + " WHERE c.post_id = ? ORDER BY c.id",
                        COMMENT,
                        viewerParam(viewerId),
                        id);
        return jdbc
                .query(
                        POST_SELECT + " WHERE p.id = ?",
                        (row, index) ->
                                new PostDetail(
                                        row.getLong("id"),
                                        row.getString("category"),
                                        row.getString("title"),
                                        row.getString("content"),
                                        String.valueOf(row.getLong("user_id")),
                                        row.getString("nickname"),
                                        imageUrl(row),
                                        row.getObject("created_at", OffsetDateTime.class),
                                        row.getObject("updated_at", OffsetDateTime.class),
                                        row.getLong("like_count"),
                                        row.getBoolean("liked"),
                                        comments),
                        viewerParam(viewerId),
                        id)
                .stream()
                .findFirst();
    }

    @Transactional(readOnly = true)
    public Optional<Long> postAuthor(long id) {
        return jdbc
                .queryForList("SELECT user_id FROM board_posts WHERE id = ?", Long.class, id)
                .stream()
                .findFirst();
    }

    @Transactional(readOnly = true)
    public Optional<Long> commentAuthor(long id) {
        return jdbc
                .queryForList("SELECT user_id FROM board_comments WHERE id = ?", Long.class, id)
                .stream()
                .findFirst();
    }

    /** 글의 이미지. 글이 없거나 이미지가 없으면 비어 있다. */
    @Transactional(readOnly = true)
    public Optional<StoredImage> image(long id) {
        return jdbc
                .query(
                        "SELECT image_name, image_type FROM board_posts WHERE id = ?",
                        (row, index) -> new StoredImage(row.getString(1), row.getString(2)),
                        id)
                .stream()
                .filter(image -> image.name() != null)
                .findFirst();
    }

    public long createPost(
            long userId, String category, String title, String content, StoredImage image) {
        return insert(
                "INSERT INTO board_posts (user_id, category, title, content, image_name,"
                        + " image_type) VALUES (?, ?, ?, ?, ?, ?)",
                userId,
                category,
                title,
                content,
                image == null ? null : image.name(),
                image == null ? null : image.type());
    }

    public void updatePost(long id, String title, String content) {
        jdbc.update(
                "UPDATE board_posts SET title = ?, content = ?, updated_at = CURRENT_TIMESTAMP"
                        + " WHERE id = ?",
                title,
                content,
                id);
    }

    /** null이면 이미지를 뗀다. */
    public void setImage(long id, StoredImage image) {
        jdbc.update(
                "UPDATE board_posts SET image_name = ?, image_type = ? WHERE id = ?",
                image == null ? null : image.name(),
                image == null ? null : image.type(),
                id);
    }

    public void deletePost(long id) {
        jdbc.update("DELETE FROM board_posts WHERE id = ?", id);
    }

    public Comment createComment(long postId, long userId, String content) {
        long id =
                insert(
                        "INSERT INTO board_comments (post_id, user_id, content) VALUES (?, ?, ?)",
                        postId,
                        userId,
                        content);
        return comment(id, userId);
    }

    public Comment updateComment(long id, long viewerId, String content) {
        jdbc.update("UPDATE board_comments SET content = ? WHERE id = ?", content, id);
        return comment(id, viewerId);
    }

    public void deleteComment(long id) {
        jdbc.update("DELETE FROM board_comments WHERE id = ?", id);
    }

    /**
     * 이미 눌렀으면 그대로 둔다. PostgreSQL은 실패한 INSERT가 트랜잭션을 깨므로 먼저 확인한다. 같은 사람이 동시에 두 번 누르면 둘 다 "안 눌렀음"을 보고
     * 두 줄을 넣을 수 있어(PostgreSQL READ COMMITTED), 그 사람의 users 행을 잠가 확인과 넣기를 한 번에 하나씩 한다.
     */
    public LikeStatus like(LikeTarget target, long targetId, long userId) {
        jdbc.queryForObject("SELECT id FROM users WHERE id = ? FOR UPDATE", Long.class, userId);
        if (!likeStatus(target, targetId, userId).liked()) {
            jdbc.update(
                    "INSERT INTO board_likes (user_id, " + target.column + ") VALUES (?, ?)",
                    userId,
                    targetId);
        }
        return likeStatus(target, targetId, userId);
    }

    public LikeStatus unlike(LikeTarget target, long targetId, long userId) {
        jdbc.update(
                "DELETE FROM board_likes WHERE " + target.column + " = ? AND user_id = ?",
                targetId,
                userId);
        return likeStatus(target, targetId, userId);
    }

    private LikeStatus likeStatus(LikeTarget target, long targetId, long userId) {
        String where = " FROM board_likes WHERE " + target.column + " = ?";
        long count = jdbc.queryForObject("SELECT COUNT(*)" + where, Long.class, targetId);
        long mine =
                jdbc.queryForObject(
                        "SELECT COUNT(*)" + where + " AND user_id = ?",
                        Long.class,
                        targetId,
                        userId);
        return new LikeStatus(count, mine > 0);
    }

    private Comment comment(long id, long viewerId) {
        return jdbc.queryForObject(COMMENT_SELECT + " WHERE c.id = ?", COMMENT, viewerId, id);
    }

    private static long viewerParam(Long viewerId) {
        return viewerId == null ? -1L : viewerId;
    }

    // 파일명을 v에 붙여 이미지를 바꾸면 주소도 바뀌게 한다(브라우저 캐시 무효화).
    private static String imageUrl(ResultSet row) throws SQLException {
        String name = row.getString("image_name");
        return name == null ? null : "/board/posts/" + row.getLong("id") + "/image?v=" + name;
    }

    // 새 행의 id를 돌려준다. H2와 PostgreSQL 모두 컬럼 이름으로 생성 키를 받는다.
    private long insert(String sql, Object... values) {
        var keys = new GeneratedKeyHolder();
        jdbc.update(
                connection -> {
                    PreparedStatement statement =
                            connection.prepareStatement(sql, new String[] {"id"});
                    for (int i = 0; i < values.length; i++) {
                        statement.setObject(i + 1, values[i]);
                    }
                    return statement;
                },
                keys);
        return keys.getKey().longValue();
    }
}
