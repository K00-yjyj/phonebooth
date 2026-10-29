package com.ssafy.backend.site;

import java.util.Set;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.server.ResponseStatusException;

@RestController
public class SiteController {
    private static final Set<String> NOTICE_TYPES = Set.of("notice", "update", "event");
    private final SiteRepository repository;

    public SiteController(SiteRepository repository) {
        this.repository = repository;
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

    @GetMapping("/rankings")
    public PageResponse<RankingEntry> rankings(
            @RequestParam(defaultValue = "0") int page,
            @RequestParam(defaultValue = "20") int size) {
        validatePage(page, size);
        return repository.rankings(page, size);
    }

    private static void validatePage(int page, int size) {
        if (page < 0 || size < 1 || size > 50) {
            throw new ResponseStatusException(
                    HttpStatus.BAD_REQUEST, "페이지는 0 이상, 목록 크기는 1~50이어야 합니다.");
        }
    }
}
