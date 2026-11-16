# 백엔드

Java 21, Spring Boot 4.1.2, Gradle 기반의 Spring Web MVC 서버다.
Spring Initializr로 생성했으며, Gradle은 포함된 Wrapper로 실행한다.

## 실행

프로젝트 루트의 PowerShell에서 실행한다. JDK 21과 인터넷 연결이 필요하며,
첫 실행 시 Gradle과 의존성을 다운로드한다.

```powershell
cd backend
.\gradlew.bat bootRun
```

기본 주소는 `http://localhost:8080`이다. `/actuator/health`는 배포 상태를 확인하고, 웹 콘텐츠 API는 아래 경로로 제공한다. 루트(`/`)는 404다.
서버는 `Ctrl+C`로 종료한다.

macOS/Linux에서는 `sh ./gradlew bootRun`을 사용한다.

## 검증 및 빌드

```powershell
.\gradlew.bat test bootJar
```

실행 JAR은 `build/libs/backend-0.0.1-SNAPSHOT.jar`에 생성된다.

## 웹 콘텐츠 API

| 백엔드 직접 호출 | 웹에서 호출 | 내용 |
| --- | --- | --- |
| `GET /home` | `GET /api/home` | 최신 소식 5개와 랭킹 상위 5명 |
| `GET /notices` | `GET /api/notices` | 소식 목록. 선택 type=notice/update/event, page=0, size=10 |
| `GET /notices/{id}` | `GET /api/notices/{id}` | 본문을 포함한 소식 상세. 없는 글·미공개 예약 글은 404 |
| `GET /rankings` | `GET /api/rankings` | 랭킹. 최고 도달 단계(`bestStage`) 순, 같으면 탈출 횟수 순. 항목에 사망 수(`deaths`)·총 플레이 시간(`seconds`) 포함. page=0, size=20. `sort`(rank·bestStage·escapes·escapeRate·deaths·matches·seconds, 기본 rank)·`order`(asc·desc, 기본 asc)로 표를 다시 정렬할 수 있고 순위 숫자는 정렬과 무관하게 랭킹 기준이다(S15P31E107-468). 잘못된 값은 400 |
| `GET /players/{playerId}` | `GET /api/players/{playerId}` | 개인 전적: 순위·최고 단계·판·게임 수, 탈출·사망·낙오, 총 플레이 시간·가장 긴 판, 첫·최근 플레이, 개인 기록 합계 `totals { missionsDone, hits, longestSurvival, distance, callSeconds, mimicked, chased, diedInCall, revived, revives }`(값을 보낸 판이 없으면 각 값 null, S15P31E107-439), 단계별(플레이·탈출·최단 탈출), 최근 10게임과 그 게임의 내 결과, 자주 함께한 팀원 5명, 받은 칭호 `titles [{ kind, count }]`(많이 받은 순, S15P31E107-462). 없으면 404 |
| `GET /matches` | `GET /api/matches` | 게임 단위 전적(이어진 단계들을 `runId`로 묶음, 없으면 판 하나). 최근 게임부터, page=0, size=20. 항목 `{ gameId, playedAt, hostNickname, players, stage, stages, cleared, escaped, seconds, version }` |
| `GET /matches/{gameId}` | `GET /api/matches/{gameId}` | 게임 상세 `{ game, stages: [{ matchId, stage, success, escaped, seconds, missionsCompleted, missionsTarget, members: [{ nickname, outcome, escaped, host, stats: { missionsDone, hits, survivalSeconds, distance, callSeconds, mimicked, chased, diedInCall, revived, revives, deaths, titles } }] }] }`. `stats`의 값은 1.0.7까지의 기록이면 null이다(S15P31E107-439). 단계 순, 대표(방장)가 첫 줄. 없으면 404 |
| `POST /game/results` | `POST /api/game/results` | 게임이 판마다 보내는 내 결과 `{ matchId, playerId, nickname, escaped }`. 선택값으로 개인 기록 `missionsDone`(조작해 끝낸 미션 0~100)·`hits`(0~100)·`survivalSeconds`·`distance`(m, 0~100000)·`callSeconds`, S15P31E107-462부터 `mimicked`·`chased`·`revived`·`revives`·`deaths`(0~100)·`diedInCall`과 칭호 `titles`(게임 `RoundTitleKind` 이름 배열, 최대 8개·영문자만)를 받는다. 헤더 `X-Game-Key` 필요. 처음이면 201, 같은 판·같은 플레이어면 200(다시 세지 않음), 키가 틀리면 403, 형식이 틀리거나 말이 안 되는 결과면 400, 같은 플레이어가 30초 안에 다른 판을 또 보내면 429 |
| `POST /telemetry/matches` | `POST /api/telemetry/matches` | 게임 호스트가 판이 끝난 뒤 올리는 매치 로그(gzip JSON Lines, 첫 줄 `{"type":"match"...`). 로그인 없이 받는다. `app.telemetry.dir`의 `<UTC 날짜>/`에 파일로 저장하고 DB는 쓰지 않는다. 받으면 201, 1 MB(`app.telemetry.max-bytes`)를 넘으면 413, gzip이 아니거나 첫 줄이 판 정보가 아니면 400, 그날 받은 양이 500 MB(`app.telemetry.matches-max-day-bytes`)를 넘으면 429, 남은 디스크가 1 GB(`app.telemetry.min-free-bytes`) 아래면 507. 웹 Nginx가 IP당 분당 6건(burst 10)으로 제한한다 |
| `POST /telemetry/errors` | `POST /api/telemetry/errors` | 게임이 접속 결과·연결 끊김·런타임 예외를 보내는 보고 한 건 `{ kind, message, stack, version, os, scene, role, runId, launchId, uptime, protocol, region, seconds, rtt, breadcrumbs }`(S15P31E107-548). `kind`(64자)·`message`(2000자) 필수, `stack`·`breadcrumbs` 8000자, `protocol` 16자, 나머지 64자(os 200자), 숫자는 0 이상. 서버가 `receivedAt`을 붙여 `app.telemetry.dir`의 `errors/<UTC 날짜>.jsonl`에 한 줄씩 덧붙인다(배포는 서버 `telemetry/errors/`). DB는 쓰지 않는다. 받으면 201, 64 KB(`app.telemetry.errors-max-bytes`)를 넘으면 413, 형식·길이가 틀리면 400, 하루 파일이 50 MB(`app.telemetry.errors-max-day-bytes`)를 넘으면 429. 웹 Nginx가 IP당 분당 30건으로 제한한다 |

목록 응답은 `{ items, page, size, totalElements, totalPages }`다. page는 0 이상, size는 1~50이다. 잘못된 분류·페이지는 400이다. 공개일이 지난 글만 공개일·ID 내림차순으로 조회한다. 랭킹은 플레이 횟수가 1 이상인 기록만 최고 도달 단계, 탈출 횟수 내림차순으로 조회하며, 둘 다 같으면 같은 순위(1, 1, 3)를 부여한다. 게임 ID(`run_id`)가 없는 1.0.6 이전 기록은 `LegacyRunLinker`가 백엔드 시작 때와 게임 ID 없는 2단계 이상 결과를 받을 때, 다음 단계 시작 직전 15분 안에 끝난 앞 단계 클리어 판 중 같은 플레이어가 겹치는 가장 가까운 판과 묶는다(run_id = 첫 판의 match_id). 최고 도달 단계(`player_stats.best_stage`)는 플레이한 가장 높은 단계(`game_results.difficulty`)이고 백엔드 시작 때 원본으로 다시 맞춘다. 같은 순위 안에서는 playerId 순으로 고정한다. 상세 응답과 필드 계약은 `frontend/README.md`, `site/` DTO를 따른다.

## 인증 API

| 백엔드 직접 호출 | 내용 |
| --- | --- |
| `POST /auth/signup` | `{ email, nickname, password }` → 201 `{ token, user: { id, nickname, admin } }`. 중복 이메일·닉네임 409, 잘못된 입력 400 |
| `POST /auth/login` | `{ email, password }` → `{ token, user }`. 틀리면 401 |
| `GET /auth/me` | `Authorization: Bearer <token>`의 사용자. 없거나 만료면 401 |
| `POST /auth/logout` | 해당 토큰의 세션 삭제, 204 |
| `POST /auth/launch-code` | 로그인 필요. 게임 실행용 1회용 코드 `{ code }`(2분, 한 번만). 사이트 GAME START가 `phonebooth://play?code=`로 넘긴다 |
| `POST /auth/launch-code/exchange` | `{ code }` → `{ token, user }`. 게임이 코드를 세션으로 바꾼다. 만료·이미 쓴 코드는 401 |

이메일은 소문자로 저장한다. 닉네임 2~12자(제어 문자·`<`·`>`·줄바꿈·폭 없는 공백 같은 보이지 않는 문자 불가), 비밀번호 8자 이상·72바이트 이하(BCrypt 한계). 비밀번호는 BCrypt 해시, 토큰은 무작위 값을 응답으로만 주고 DB에는 SHA-256 해시만 30일 보관한다. 쓰고 있는 토큰은 하루에 한 번 만료를 30일 뒤로 미루고(계속 플레이하면 끊기지 않음), 새 세션을 만들 때 만료된 세션을 지운다. `POST /game/results`는 토큰이 있으면 계정 결과(S15P31E107-423)로 받는다. 플레이어 ID는 `user-<id>`, 닉네임은 계정 닉네임으로 바꿔 저장해 게임에서 보낸 값은 쓰지 않는다. 토큰이 없으면 게스트(`guest####`)이고 `game_results` 원본(`user_id` NULL)에 남긴다. 게스트 결과도 전적 목록·상세에는 보이지만(S15P31E107-424, 1.0.6 이전 기록 포함) 랭킹·개인 전적에는 집계하지 않고 전적 상세의 `playerId`는 null이다.

관리자: 시작 시 `app.admin.email`(기본 `admin@phonebooth.com`) 계정이 없으면 `app.admin.password`로 `is_admin = true` 계정(닉네임 `관리자`)을 만든다. 이미 있으면 건드리지 않는다. 로컬 기본 비밀번호는 `phonebooth`, 배포는 서버 `.env`의 `ADMIN_PASSWORD`이며 비어 있으면 만들지 않는다.

## 공지 작성·자유게시판 API

쓰기 요청은 `Authorization: Bearer <token>`이 필요하다. 없거나 만료면 401, 권한이 없으면 403, 없는 글은 404다.

| 백엔드 직접 호출 | 권한 | 내용 |
| --- | --- | --- |
| `POST /notices`, `PUT /notices/{id}`, `DELETE /notices/{id}` | 관리자 | `{ type, title, content }`. 제목 1~200자, 내용 1~20000자. 작성 시 공개일은 지금 |
| `GET /board/posts` | 누구나 | 목록 `{ id, category, title, content, authorId, authorNickname, imageUrl, commentCount, likeCount, liked, createdAt }`. category=free(기본)/screenshot/fanart/gallery(스크린샷+팬아트), page=0, size=20, 최신순. 토큰을 보내면 `liked`가 내 좋아요 여부, 없으면 false |
| `GET /board/posts/{id}` | 누구나 | 본문, `imageUrl`, 댓글 목록(`comments`, 댓글마다 `likeCount`·`liked`), `likeCount`, `liked` |
| `POST /board/posts` | 회원 | multipart form `category`(free·screenshot·fanart), `title`, `content`, `image`(선택). 자유게시판은 제목 1~100자·내용 1~5000자, 갤러리는 이미지 필수·설명 1~100자이며 제목을 비우면 설명 첫 줄을 쓴다 |
| `PUT /board/posts/{id}` | 작성자 | multipart form `title`, `content`, `image`(바꿀 때), `removeImage=true`(떼기, 갤러리 글은 불가) |
| `DELETE /board/posts/{id}` | 작성자·관리자 | 댓글·좋아요·대표 이미지 파일도 함께 삭제 |
| `GET /board/posts/{id}/image` | 누구나 | 대표 이미지. `imageUrl`에 파일명(v)이 붙어 오래 캐시한다 |
| `POST /board/images` | 회원 | 본문 중간 이미지 업로드(multipart `image`) → 201 `{ url }`. 본문에 `![](url)` 한 줄로 넣으면 그 자리에 보인다. 파일만 저장한다 |
| `GET /board/images/{name}` | 누구나 | 본문 이미지. 저장 규칙(UUID.확장자)이 아닌 이름은 404 |
| `PUT/DELETE /board/posts/{id}/like`, `PUT/DELETE /board/comments/{id}/like` | 회원 | 글·댓글 좋아요·취소. 회원당 대상마다 한 번이며 중복 요청은 그대로 둔다. 응답 `{ likeCount, liked }` |
| `POST /board/posts/{id}/comments` | 회원 | `{ content }` 1~1000자 |
| `PUT /board/comments/{id}` | 작성자 | 같은 형식 |
| `DELETE /board/comments/{id}` | 작성자·관리자 | |

관리자도 남의 글·댓글은 수정하지 못하고 삭제만 한다. 업로드한 파일을 디코딩해 실제 JPG·PNG·WEBP·GIF인지 확인한다. 한 장은 5MB·4천만 픽셀 이하이며 요청 전체는 6MB 이하이다. 자유게시판 본문 이미지(`![](url)` 줄)는 한 글에 20장, 갤러리는 게시물당 1장까지다. 본문 이미지가 20장을 넘는 기존 글은 원래 장수까지 수정할 수 있다. 글·댓글 글자수는 줄바꿈 `\r\n`을 `\n` 한 글자로 세어 입력칸과 맞춘다. 저장 전에 사진 메타데이터(JPEG EXIF·XMP·IPTC·주석, PNG eXIf·텍스트, WebP EXIF·XMP)를 지워 촬영 위치(GPS)가 공개되지 않게 하고, JPEG는 회전 정보(Orientation)만 남긴다. 다시 인코딩하지 않아 화질은 그대로다. 파일은 `app.uploads.dir`(로컬 `./uploads`, 배포 compose `uploads` 볼륨 `/app/uploads`)에 무작위 이름으로 저장한다. 본문 이미지는 글을 지워도 파일이 남는다.

공지 등록은 위 API로 관리자만 한다. 게임 결과는 `POST /game/results`로 받는다(S15P31E107-413). 판 ID는 8~64자 영문·숫자·하이픈, 플레이어 ID는 1~128자 영문·숫자·`_`·`-`(게임이 PC마다 한 번 만든 값), 닉네임은 1~16자(제어 문자·꺾쇠 불가)다. 원본은 `game_results`에 남기고 `player_stats`에 판 수·탈출 수를 더하며 닉네임은 마지막 값으로 바꾼다. 로그인 없이 받으므로 완벽히 막지는 못하고 쉬운 조작만 막는다. ① 게임 키 `app.game.result-key`(게임 `MatchTelemetry.asset`의 `_resultKey`와 같은 값, 서버에서 바꾸려면 compose backend 환경에 `GAME_RESULT_KEY`를 넘기고 게임도 다시 빌드), ② 탈출이면 완료 미션 ≥ 목표 미션, 판 길이 ≥ `app.game.min-escape-seconds`(60초), 결과 종류와 탈출 여부 일치, ③ 같은 플레이어의 다른 판 제출 간격 ≥ `app.game.min-result-interval-seconds`(30초), ④ 웹 Nginx(`frontend/nginx/default.conf`)가 IP당 분당 10회(버스트 10)로 제한. 뚫리면 `game_results` 원본에서 지우고 `player_stats`를 다시 계산한다. 가짜 공지·랭킹은 넣지 않으며, 등록된 기록이 없으면 빈 목록을 반환한다.

## DB

- 로컬: H2 파일 `backend/data/phonebooth.mv.db`. `backend/`에서 실행하면 재시작해도 데이터를 유지한다. Git에서는 제외한다. H2 웹 콘솔은 노출하지 않는다.
- 배포: compose의 `SPRING_PROFILES_ACTIVE=prod`가 PostgreSQL을 선택한다. `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`와 Docker secret `/run/secrets/db_password`를 사용한다. 비밀번호를 저장소·로그에 적지 않는다.
- 테스트: `src/test/resources/application.properties`의 메모리 H2를 사용하며 테스트 데이터는 트랜잭션 종료 시 되돌린다. 운영·로컬 파일 DB를 건드리지 않는다.
- `schema.sql`은 시작 시 없는 테이블·인덱스만 생성한다. 기존 데이터를 삭제하거나 초기 샘플을 삽입하지 않는다. 테이블 구조 변경이 필요해지면 별도 마이그레이션을 추가한다.
- `site_notices`: id, type, title, content, published_at. `player_stats`: player_id, user_id(계정, 게스트는 행 없음), nickname, escapes, matches. `game_results`: match_id, player_id, nickname(그 판 당시), host(방장이 보낸 결과, 1.0.6 기록은 NULL), escaped, outcome, players, difficulty, seconds, missions_completed, missions_target, game_version, created_at(판·플레이어 쌍이 기본 키). 전적 대표는 host가 true인 사람, 없으면 가장 먼저 보낸 사람이다. `users`: id, email, nickname, password_hash, is_admin(기본 false), created_at. `user_sessions`: token_hash, user_id, expires_at. `launch_codes`: code_hash, user_id, expires_at(게임 실행 코드, 교환하면 지움). `game_results.user_id`는 계정 결과만 채운다. `board_posts`: id, user_id, title, content, category(free·screenshot·fanart, 기본 free), image_name, image_type, created_at, updated_at. 기존 DB에는 시작 시 `ALTER TABLE ... ADD COLUMN IF NOT EXISTS`로 컬럼을 더한다. `board_comments`: id, post_id, user_id, content, created_at. `board_likes`: id, user_id, post_id 또는 comment_id(둘 중 하나만). 글·댓글 좋아요를 한 테이블에 둔다. 회원·글을 지우면 딸린 글·댓글·좋아요도 지워진다(ON DELETE CASCADE). 플레이 기록의 식별자는 인증·게임 결과 수집 구현 시 동일한 player_id로 맞춘다.

SQL 초기화와 설정 파일 로딩은 [Spring Boot 데이터 초기화](https://docs.spring.io/spring-boot/how-to/data-initialization.html), [외부 설정](https://docs.spring.io/spring-boot/reference/features/external-config.html)의 기본 기능을 사용한다.

## 배포

`develop` 머지 시 CI가 `Dockerfile`로 이미지를 만들어 EC2의 Docker Compose(`deploy/compose.yaml`)에 올린다.
서버 구성·수동 배포·되돌리기는 `docs/development/deployment.md`를 본다.

## 코드 검사

Spotless(google-java-format AOSP, 4칸)와 Checkstyle(`config/checkstyle/checkstyle.xml`)을 사용한다.

```powershell
.\gradlew.bat spotlessApply   # 포맷 자동 수정
.\gradlew.bat lint            # 포맷·규칙 검사 (컴파일 포함)
```

Git 훅이 커밋·푸시 때 같은 검사를 실행한다. 커밋 때는 자동 수정 후 재검사하고, 남은 오류가 있으면 중단한다.
훅은 lint만 하고 단위 테스트는 CI가 돌린다. GitLab CI(`.gitlab-ci.yml`의 `backend-verify`)는 `backend/` 변경이 있는 MR과 `develop`·`master` 푸시에서 자동으로 `test bootJar`를 실행하고(MR에서는 Docker 이미지 빌드 확인도) 테스트 결과(JUnit)와 `build/libs/*.jar`를 1주일 보관한다. CI는 lint를 돌리지 않는다.
동작과 한계는 `docs/development/code-quality.md`의 Java·TypeScript 검사 절을 본다.
