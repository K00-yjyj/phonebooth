package com.ssafy.backend.board;

import com.ssafy.backend.auth.AuthService;
import com.ssafy.backend.auth.AuthUser;
import com.ssafy.backend.board.BoardRepository.LikeTarget;
import com.ssafy.backend.board.BoardRepository.StoredImage;
import com.ssafy.backend.site.PageResponse;
import java.util.List;
import java.util.Map;
import java.util.concurrent.TimeUnit;
import java.util.regex.Pattern;
import org.springframework.core.io.Resource;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.http.ResponseEntity;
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
import org.springframework.web.multipart.MultipartFile;
import org.springframework.web.server.ResponseStatusException;

/**
 * 자유게시판과 갤러리. 글은 category로 나뉜다(free 자유게시판, screenshot·fanart 갤러리). 읽기는 누구나, 쓰기·좋아요는 회원, 수정은 작성자,
 * 삭제는 작성자나 관리자. 글 작성·수정은 multipart form이다.
 */
@RestController
public class BoardController {
    private static final String FREE = "free";
    // 목록 category 파라미터 값. gallery는 스크린샷·팬아트 둘 다.
    private static final Map<String, List<String>> LISTS =
            Map.of(
                    FREE,
                    List.of(FREE),
                    "screenshot",
                    List.of("screenshot"),
                    "fanart",
                    List.of("fanart"),
                    "gallery",
                    List.of("screenshot", "fanart"));
    private static final int GALLERY_CAPTION_MAX = 100;
    private static final int CONTENT_MAX = 5000;
    private static final int COMMENT_MAX = 1000;
    // 본문 이미지 줄(![](/board/images/이름)). 프론트 site.ts의 INLINE_IMAGE와 INLINE_IMAGE_MAX와 같게 둔다.
    private static final int INLINE_IMAGE_MAX = 20;
    private static final Pattern INLINE_IMAGE =
            Pattern.compile(
                    "(?U)[\\s\\uFEFF]*!\\[[^\\]]*\\]\\((?:/api)?/board/images/[0-9a-f-]+\\.(?:jpg|png|webp|gif)\\)[\\s\\uFEFF]*");

    private final BoardRepository repository;
    private final AuthService auth;
    private final ImageStore images;

    public BoardController(BoardRepository repository, AuthService auth, ImageStore images) {
        this.repository = repository;
        this.auth = auth;
        this.images = images;
    }

    // 읽기는 로그인 없이 되지만 토큰이 있으면 내 좋아요 여부(liked)를 채워 준다.
    @GetMapping("/board/posts")
    public PageResponse<PostSummary> posts(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @RequestParam(defaultValue = FREE) String category,
            @RequestParam(defaultValue = "0") int page,
            @RequestParam(defaultValue = "20") int size) {
        if (page < 0 || size < 1 || size > 50) {
            throw badRequest("페이지는 0 이상, 목록 크기는 1~50이어야 합니다.");
        }
        List<String> categories = LISTS.get(category);
        if (categories == null) {
            throw badRequest("분류는 free, screenshot, fanart, gallery 중 하나여야 합니다.");
        }
        return repository.posts(categories, page, size, viewerId(header));
    }

    @GetMapping("/board/posts/{id}")
    public PostDetail post(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id) {
        return post(id, viewerId(header));
    }

    @GetMapping("/board/posts/{id}/image")
    public ResponseEntity<Resource> image(@PathVariable long id) {
        StoredImage image = repository.image(id).orElseThrow(BoardController::postNotFound);
        return inlineImage(image.name());
    }

    /** 본문 중간에 넣을 이미지. 회원만 올린다. 응답 url을 글 내용에 ![](url) 한 줄로 넣으면 그 자리에 보인다. 파일만 저장하고 DB에는 남기지 않는다. */
    @PostMapping(path = "/board/images", consumes = MediaType.MULTIPART_FORM_DATA_VALUE)
    @ResponseStatus(HttpStatus.CREATED)
    public Map<String, String> uploadInlineImage(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @RequestParam("image") List<MultipartFile> uploads) {
        auth.requireUser(header);
        MultipartFile image = singleImage(uploads);
        if (image == null) {
            throw badRequest("이미지를 선택해 주세요.");
        }
        return Map.of("url", "/board/images/" + images.save(image).name());
    }

    @GetMapping("/board/images/{name}")
    public ResponseEntity<Resource> inlineImage(@PathVariable String name) {
        String type =
                images.typeOf(name)
                        .orElseThrow(
                                () ->
                                        new ResponseStatusException(
                                                HttpStatus.NOT_FOUND, "이미지를 찾을 수 없습니다."));
        return ResponseEntity.ok()
                // 본문 주소에는 파일명, 갤러리 주소에는 버전(v)이 들어간다.
                .cacheControl(CacheControl.maxAge(365, TimeUnit.DAYS).cachePublic().immutable())
                .header("X-Content-Type-Options", "nosniff")
                .contentType(MediaType.parseMediaType(type))
                .body(images.open(name));
    }

    /**
     * multipart form: category(기본 free), title, content, image(선택). 갤러리(screenshot·fanart)는 이미지가
     * 필수이고 content가 한두 문장 설명이며 title을 비우면 설명 앞부분을 쓴다.
     */
    @PostMapping(path = "/board/posts", consumes = MediaType.MULTIPART_FORM_DATA_VALUE)
    @ResponseStatus(HttpStatus.CREATED)
    public PostDetail createPost(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @RequestParam(defaultValue = FREE) String category,
            @RequestParam(required = false) String title,
            @RequestParam(required = false) String content,
            @RequestParam(name = "image", required = false) List<MultipartFile> uploads) {
        AuthUser user = auth.requireUser(header);
        boolean gallery = !FREE.equals(category);
        if (!LISTS.containsKey(category) || "gallery".equals(category)) {
            throw badRequest("분류는 free, screenshot, fanart 중 하나여야 합니다.");
        }
        MultipartFile image = singleImage(uploads);
        if (gallery && image == null) {
            throw badRequest("갤러리에는 이미지를 올려야 합니다.");
        }
        String text = validContent(content, gallery, INLINE_IMAGE_MAX);
        String heading = validTitle(title, text, gallery);
        StoredImage stored = store(image);
        long userId = Long.parseLong(user.id());
        try {
            return post(repository.createPost(userId, category, heading, text, stored), userId);
        } catch (RuntimeException e) {
            // 글을 못 만들었으면 올린 파일을 남기지 않는다.
            if (stored != null) {
                images.delete(stored.name());
            }
            throw e;
        }
    }

    /** multipart form: title, content, image(바꿀 때만), removeImage=true(이미지 떼기). */
    @PutMapping(path = "/board/posts/{id}", consumes = MediaType.MULTIPART_FORM_DATA_VALUE)
    public PostDetail updatePost(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id,
            @RequestParam(required = false) String title,
            @RequestParam(required = false) String content,
            @RequestParam(name = "image", required = false) List<MultipartFile> uploads,
            @RequestParam(defaultValue = "false") boolean removeImage) {
        AuthUser user = auth.requireUser(header);
        PostDetail current = post(id, null);
        requireAuthor(user, Long.parseLong(current.authorId()), "본인 글만 수정할 수 있습니다.");
        boolean gallery = !FREE.equals(current.category());
        MultipartFile image = singleImage(uploads);
        if (gallery && removeImage && image == null) {
            throw badRequest("갤러리 글의 이미지는 뗄 수 없습니다. 다른 이미지로 바꿔 주세요.");
        }
        long imageLimit = Math.max(INLINE_IMAGE_MAX, inlineImageCount(current.content()));
        String text = validContent(content, gallery, imageLimit);
        String heading = validTitle(title, text, gallery);
        StoredImage stored = store(image);
        repository.updatePost(id, heading, text);
        if (stored != null || removeImage) {
            repository.image(id).ifPresent(old -> images.delete(old.name()));
            repository.setImage(id, stored);
        }
        return post(id, Long.parseLong(user.id()));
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
        repository.image(id).ifPresent(image -> images.delete(image.name()));
        repository.deletePost(id);
    }

    @PutMapping("/board/posts/{id}/like")
    public LikeStatus likePost(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id) {
        AuthUser user = auth.requireUser(header);
        repository.postAuthor(id).orElseThrow(BoardController::postNotFound);
        return repository.like(LikeTarget.POST, id, Long.parseLong(user.id()));
    }

    @DeleteMapping("/board/posts/{id}/like")
    public LikeStatus unlikePost(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id) {
        AuthUser user = auth.requireUser(header);
        repository.postAuthor(id).orElseThrow(BoardController::postNotFound);
        return repository.unlike(LikeTarget.POST, id, Long.parseLong(user.id()));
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
        return repository.updateComment(id, Long.parseLong(user.id()), validComment(request));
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

    @PutMapping("/board/comments/{id}/like")
    public LikeStatus likeComment(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id) {
        AuthUser user = auth.requireUser(header);
        repository.commentAuthor(id).orElseThrow(BoardController::commentNotFound);
        return repository.like(LikeTarget.COMMENT, id, Long.parseLong(user.id()));
    }

    @DeleteMapping("/board/comments/{id}/like")
    public LikeStatus unlikeComment(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header,
            @PathVariable long id) {
        AuthUser user = auth.requireUser(header);
        repository.commentAuthor(id).orElseThrow(BoardController::commentNotFound);
        return repository.unlike(LikeTarget.COMMENT, id, Long.parseLong(user.id()));
    }

    private PostDetail post(long id, Long viewerId) {
        return repository.post(id, viewerId).orElseThrow(BoardController::postNotFound);
    }

    private Long viewerId(String header) {
        return auth.currentUser(header).map(user -> Long.parseLong(user.id())).orElse(null);
    }

    private StoredImage store(MultipartFile image) {
        return image == null ? null : images.save(image);
    }

    private static MultipartFile singleImage(List<MultipartFile> uploads) {
        if (uploads == null || uploads.isEmpty()) {
            return null;
        }
        if (uploads.size() > 1) {
            throw badRequest("이미지는 한 번에 1장만 첨부할 수 있습니다.");
        }
        MultipartFile image = uploads.getFirst();
        return image.isEmpty() && "".equals(image.getOriginalFilename()) ? null : image;
    }

    private static void requireAuthor(AuthUser user, long author, String message) {
        if (Long.parseLong(user.id()) != author) {
            throw new ResponseStatusException(HttpStatus.FORBIDDEN, message);
        }
    }

    private static long inlineImageCount(String content) {
        return content.lines().filter(line -> INLINE_IMAGE.matcher(line).matches()).count();
    }

    private static String validContent(String content, boolean gallery, long imageLimit) {
        int max = gallery ? GALLERY_CAPTION_MAX : CONTENT_MAX;
        String text = normalizeLineBreaks(content);
        if (text == null || text.isBlank() || text.strip().length() > max) {
            throw badRequest(gallery ? "설명은 1~100자로 입력해 주세요." : "내용은 1~5000자로 입력해 주세요.");
        }
        if (inlineImageCount(text) > imageLimit) {
            throw badRequest("이미지는 한 글에 " + imageLimit + "장까지 넣을 수 있습니다.");
        }
        return text.strip();
    }

    // 브라우저는 form 전송 때 줄바꿈을 \r\n으로 바꾼다. 입력칸이 센 글자수(줄바꿈 1자)와 맞추려고 \n으로 되돌린다.
    private static String normalizeLineBreaks(String text) {
        return text == null ? null : text.replace("\r\n", "\n");
    }

    // 갤러리는 제목을 생략할 수 있다. 그때는 설명의 첫 줄 앞부분을 제목으로 쓴다.
    private static String validTitle(String title, String content, boolean gallery) {
        String heading = title == null ? "" : title.strip();
        if (heading.isEmpty() && gallery) {
            String firstLine = content.lines().findFirst().orElse(content);
            heading = firstLine.length() > 100 ? firstLine.substring(0, 100) : firstLine;
        }
        if (heading.isEmpty() || heading.length() > 100) {
            throw badRequest("제목은 1~100자로 입력해 주세요.");
        }
        return heading;
    }

    private static String validComment(CommentRequest request) {
        String text = normalizeLineBreaks(request.content());
        if (text == null || text.isBlank() || text.strip().length() > COMMENT_MAX) {
            throw badRequest("댓글은 1~1000자로 입력해 주세요.");
        }
        return text.strip();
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
