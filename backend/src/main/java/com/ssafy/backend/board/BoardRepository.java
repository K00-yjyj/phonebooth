package com.ssafy.backend.board;

import com.ssafy.backend.site.PageResponse;
import java.sql.PreparedStatement;
import java.time.OffsetDateTime;
import java.util.Optional;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.core.RowMapper;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.stereotype.Repository;
import org.springframework.transaction.annotation.Transactional;

@Repository
@Transactional
public class BoardRepository {
    private static final RowMapper<Comment> COMMENT =
            (row, index) ->
                    new Comment(
                            row.getLong("id"),
                            row.getString("content"),
                            String.valueOf(row.getLong("user_id")),
                            row.getString("nickname"),
                            row.getObject("created_at", OffsetDateTime.class));

    private final JdbcTemplate jdbc;

    public BoardRepository(JdbcTemplate jdbc) {
        this.jdbc = jdbc;
    }

    @Transactional(readOnly = true)
    public PageResponse<PostSummary> posts(int page, int size) {
        long count = jdbc.queryForObject("SELECT COUNT(*) FROM board_posts", Long.class);
        var items =
                jdbc.query(
                        "SELECT p.id, p.title, u.nickname, p.created_at,"
                                + " (SELECT COUNT(*) FROM board_comments c WHERE c.post_id = p.id)"
                                + " AS comment_count"
                                + " FROM board_posts p JOIN users u ON u.id = p.user_id"
                                + " ORDER BY p.id DESC LIMIT ? OFFSET ?",
                        (row, index) ->
                                new PostSummary(
                                        row.getLong("id"),
                                        row.getString("title"),
                                        row.getString("nickname"),
                                        row.getLong("comment_count"),
                                        row.getObject("created_at", OffsetDateTime.class)),
                        size,
                        (long) page * size);
        return PageResponse.of(items, page, size, count);
    }

    @Transactional(readOnly = true)
    public Optional<PostDetail> post(long id) {
        var comments =
                jdbc.query(
                        "SELECT c.id, c.content, c.user_id, u.nickname, c.created_at"
                                + " FROM board_comments c JOIN users u ON u.id = c.user_id"
                                + " WHERE c.post_id = ? ORDER BY c.id",
                        COMMENT,
                        id);
        return jdbc
                .query(
                        "SELECT p.id, p.title, p.content, p.user_id, u.nickname, p.created_at,"
                                + " p.updated_at FROM board_posts p"
                                + " JOIN users u ON u.id = p.user_id WHERE p.id = ?",
                        (row, index) ->
                                new PostDetail(
                                        row.getLong("id"),
                                        row.getString("title"),
                                        row.getString("content"),
                                        String.valueOf(row.getLong("user_id")),
                                        row.getString("nickname"),
                                        row.getObject("created_at", OffsetDateTime.class),
                                        row.getObject("updated_at", OffsetDateTime.class),
                                        comments),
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

    public long createPost(long userId, String title, String content) {
        return insert(
                "INSERT INTO board_posts (user_id, title, content) VALUES (?, ?, ?)",
                userId,
                title,
                content);
    }

    public void updatePost(long id, String title, String content) {
        jdbc.update(
                "UPDATE board_posts SET title = ?, content = ?, updated_at = CURRENT_TIMESTAMP"
                        + " WHERE id = ?",
                title,
                content,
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
        return comment(id);
    }

    public Comment updateComment(long id, String content) {
        jdbc.update("UPDATE board_comments SET content = ? WHERE id = ?", content, id);
        return comment(id);
    }

    public void deleteComment(long id) {
        jdbc.update("DELETE FROM board_comments WHERE id = ?", id);
    }

    private Comment comment(long id) {
        return jdbc.queryForObject(
                "SELECT c.id, c.content, c.user_id, u.nickname, c.created_at"
                        + " FROM board_comments c JOIN users u ON u.id = c.user_id WHERE c.id = ?",
                COMMENT,
                id);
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
