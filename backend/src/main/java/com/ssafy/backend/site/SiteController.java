package com.ssafy.backend.site;

import com.ssafy.backend.auth.AuthService;
import java.util.Set;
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

@RestController
public class SiteController {
    private static final Set<String> NOTICE_TYPES = Set.of("notice", "update", "event");
    private final SiteRepository repository;
    private final AuthService auth;

    public SiteController(SiteRepository repository, AuthService auth) {
        this.repository = repository;
        this.auth = auth;
    }

    @GetMapping("/home")
    public HomeSummary home() {
        return repository.home();
    }

    @GetMapping("/notices")
    public PageResponse<NoticeSummary> notices(
            @RequestParam(required = false) String type,
            @RequestParam(defaultValue = "0") int page,
            @RequestParam(defaultValue = "10") int size) {
        validatePage(page, size);
        if (type != null && !NOTICE_TYPES.contains(type)) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "올바른 소식 분류를 선택해 주세요.");
        }
        return repository.notices(type, page, size);
    }

    @GetMapping("/notices/{id}")
    public NoticeDetail notice(@PathVariable long id) {
        return repository
                .notice(id)
                .orElseThrow(
                        () -> new ResponseStatusException(HttpStatus.NOT_FOUND, "소식을 찾을 수 없습니다."));
    }

    // 공지 작성·수정·삭제는 관리자(users.is_admin)만 할 수 있다.
    @PostMapping("/notices")
    @ResponseStatus(HttpStatus.CREATED)
    public NoticeDetail createNotice(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @RequestBody NoticeRequest request) {
        auth.requireAdmin(header);
        validateNotice(request);
        return notice(
                repository.createNotice(
                        request.type(), request.title().strip(), request.content().strip()));
    }

    @PutMapping("/notices/{id}")
    public NoticeDetail updateNotice(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id,
            @RequestBody NoticeRequest request) {
        auth.requireAdmin(header);
        validateNotice(request);
        if (!repository.updateNotice(
                id, request.type(), request.title().strip(), request.content().strip())) {
            throw new ResponseStatusException(HttpStatus.NOT_FOUND, "소식을 찾을 수 없습니다.");
        }
        return notice(id);
    }

    @DeleteMapping("/notices/{id}")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void deleteNotice(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id) {
        auth.requireAdmin(header);
        if (!repository.deleteNotice(id)) {
            throw new ResponseStatusException(HttpStatus.NOT_FOUND, "소식을 찾을 수 없습니다.");
        }
    }

    // sort는 rank·bestStage·escapes·escapeRate·deaths·matches·seconds, order는
    // asc·desc(S15P31E107-468).
    @GetMapping("/rankings")
    public PageResponse<RankingEntry> rankings(
            @RequestParam(defaultValue = "0") int page,
            @RequestParam(defaultValue = "20") int size,
            @RequestParam(defaultValue = "rank") String sort,
            @RequestParam(defaultValue = "asc") String order) {
        validatePage(page, size);
        if (!SiteRepository.isRankingSort(sort)) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "정렬 기준이 올바르지 않습니다.");
        }
        if (!order.equals("asc") && !order.equals("desc")) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "정렬 방향은 asc 또는 desc여야 합니다.");
        }
        return repository.rankings(page, size, sort, order.equals("asc"));
    }

    private static void validateNotice(NoticeRequest request) {
        if (request.type() == null || !NOTICE_TYPES.contains(request.type())) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "올바른 소식 분류를 선택해 주세요.");
        }
        if (request.title() == null
                || request.title().isBlank()
                || request.title().strip().length() > 200) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "제목은 1~200자로 입력해 주세요.");
        }
        if (request.content() == null
                || request.content().isBlank()
                || request.content().length() > 20000) {
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST, "내용은 1~20000자로 입력해 주세요.");
        }
    }

    private static void validatePage(int page, int size) {
        if (page < 0 || size < 1 || size > 50) {
            throw new ResponseStatusException(
                    HttpStatus.BAD_REQUEST, "페이지는 0 이상, 목록 크기는 1~50이어야 합니다.");
        }
    }
}
