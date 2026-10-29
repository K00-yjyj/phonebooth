package com.ssafy.backend.board;

import com.ssafy.backend.auth.AuthService;
import com.ssafy.backend.auth.AuthUser;
import com.ssafy.backend.site.PageResponse;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.server.ResponseStatusException;

/** 자유게시판. 읽기는 누구나, 쓰기는 회원, 수정은 작성자, 삭제는 작성자나 관리자. */
@RestController
public class BoardController {
    private final BoardRepository repository;
    private final AuthService auth;

    public BoardController(BoardRepository repository, AuthService auth) {
        this.repository = repository;
        this.auth = auth;
    }

    @GetMapping("/board/posts")
    public PageResponse<PostSummary> posts(
            @RequestParam(defaultValue = "0") int page,
            @RequestParam(defaultValue = "20") int size) {
        if (page < 0 || size < 1 || size > 50) {
            throw badRequest("페이지는 0 이상, 목록 크기는 1~50이어야 합니다.");
        }
        return repository.posts(page, size);
    }

    @GetMapping("/board/posts/{id}")
    public PostDetail post(@PathVariable long id) {
        return repository.post(id).orElseThrow(BoardController::postNotFound);
    }

    @PostMapping("/board/posts")
    @ResponseStatus(HttpStatus.CREATED)
    public PostDetail createPost(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @RequestBody PostRequest request) {
        AuthUser user = auth.requireUser(header);
        validatePost(request);
        return post(
                repository.createPost(
                        Long.parseLong(user.id()),
                        request.title().strip(),
                        request.content().strip()));
    }

    @PutMapping("/board/posts/{id}")
    public PostDetail updatePost(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id,
            @RequestBody PostRequest request) {
        AuthUser user = auth.requireUser(header);
        long author = repository.postAuthor(id).orElseThrow(BoardController::postNotFound);
        requireAuthor(user, author, "본인 글만 수정할 수 있습니다.");
        validatePost(request);
        repository.updatePost(id, request.title().strip(), request.content().strip());
        return post(id);
    }

    @DeleteMapping("/board/posts/{id}")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void deletePost(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id) {
        AuthUser user = auth.requireUser(header);
        long author = repository.postAuthor(id).orElseThrow(BoardController::postNotFound);
        if (!user.admin()) {
            requireAuthor(user, author, "본인 글만 삭제할 수 있습니다.");
        }
        repository.deletePost(id);
    }

    @PostMapping("/board/posts/{id}/comments")
    @ResponseStatus(HttpStatus.CREATED)
    public Comment createComment(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id,
            @RequestBody CommentRequest request) {
        AuthUser user = auth.requireUser(header);
        repository.postAuthor(id).orElseThrow(BoardController::postNotFound);
        return repository.createComment(id, Long.parseLong(user.id()), validComment(request));
    }

    @PutMapping("/board/comments/{id}")
    public Comment updateComment(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id,
            @RequestBody CommentRequest request) {
        AuthUser user = auth.requireUser(header);
        long author = repository.commentAuthor(id).orElseThrow(BoardController::commentNotFound);
        requireAuthor(user, author, "본인 댓글만 수정할 수 있습니다.");
        return repository.updateComment(id, validComment(request));
    }

    @DeleteMapping("/board/comments/{id}")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void deleteComment(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id) {
        AuthUser user = auth.requireUser(header);
        long author = repository.commentAuthor(id).orElseThrow(BoardController::commentNotFound);
        if (!user.admin()) {
            requireAuthor(user, author, "본인 댓글만 삭제할 수 있습니다.");
        }
        repository.deleteComment(id);
    }

    private static void requireAuthor(AuthUser user, long author, String message) {
        if (Long.parseLong(user.id()) != author) {
            throw new ResponseStatusException(HttpStatus.FORBIDDEN, message);
        }
    }

    private static void validatePost(PostRequest request) {
        if (request.title() == null
                || request.title().isBlank()
                || request.title().strip().length() > 100) {
            throw badRequest("제목은 1~100자로 입력해 주세요.");
        }
        if (request.content() == null
                || request.content().isBlank()
                || request.content().length() > 5000) {
            throw badRequest("내용은 1~5000자로 입력해 주세요.");
        }
    }

    private static String validComment(CommentRequest request) {
        if (request.content() == null
                || request.content().isBlank()
                || request.content().strip().length() > 1000) {
            throw badRequest("댓글은 1~1000자로 입력해 주세요.");
        }
        return request.content().strip();
    }

    private static ResponseStatusException postNotFound() {
        return new ResponseStatusException(HttpStatus.NOT_FOUND, "글을 찾을 수 없습니다.");
    }

    private static ResponseStatusException commentNotFound() {
        return new ResponseStatusException(HttpStatus.NOT_FOUND, "댓글을 찾을 수 없습니다.");
    }

    private static ResponseStatusException badRequest(String message) {
        return new ResponseStatusException(HttpStatus.BAD_REQUEST, message);
    }
}
