# 프런트엔드

React 19 + Vite 8 + TypeScript 5.9 + Tailwind CSS 4 + React Router 7로 만든 PHONE BOOTH 공식 사이트다.
메인에는 게임 시작, 최신 소식 5개, 상위 랭킹 5개와 상세 페이지 바로가기를 배치한다. 게임 소개·공지·랭킹 등의 전체 내용은 별도 페이지에서 보여 준다. 모바일·태블릿·데스크톱 반응형이다.

## 페이지

| 주소                | 내용                                                                              |
| ------------------- | --------------------------------------------------------------------------------- |
| `/`                 | 게임 시작·최신 소식·상위 랭킹·각 페이지 미리보기                                  |
| `/about`            | 게임 소개·주요 특징                                                               |
| `/notices`          | 전체 소식, 공지·업데이트·이벤트 분류, 10개 단위 페이지 이동                       |
| `/notices/:id`      | 소식 본문                                                                         |
| `/ranking`          | 탭 `개인 랭킹`(최고 도달 단계 순)·`전적`(`?tab=games`, 게임 단위)                 |
| `/players/:id`      | 개인 전적(랭킹·전적에서 닉네임 클릭): 요약·단계별 기록·최근 게임·자주 함께한 팀원 |
| `/matches/:id`      | 게임 상세: 단계별 결과와 팀원 전원(탈출·사망·낙오). `/matches`는 전적 탭으로 이동 |
| `/gallery`          | 공식 스크린샷 + 회원 스크린샷·팬아트, 업로드·확대 보기                            |
| `/guide`            | 플레이 흐름·FAQ                                                                   |
| `/download`         | 다운로드 상태·실행 환경                                                           |
| `/login`, `/signup` | 기존 계정 화면, 인증 API는 후속 구현                                              |

이전 `/#about` 등의 링크는 해당 새 페이지로 이동한다. 메뉴는 현재 페이지를 표시하며, 경로가 바뀌면 화면 상단으로 이동한다. 잘못된 주소에는 페이지 안내를 표시한다.

## 백엔드 연동

`src/lib/api.ts`의 `api.get/post`로 같은 도메인의 `/api/`를 호출한다. 웹 콘텐츠 계약은 `src/lib/site.ts`에서 관리하고, `useApi`로 로딩·오류·데이터를 구분한다. Nginx와 Vite 프록시는 `/api/` 접두사를 제거해 `backend:8080` 또는 `localhost:8080`으로 넘긴다. 백엔드를 함께 실행해야 실제 API가 응답한다.

구현된 읽기 API:

| API                                                          | 응답                                                         | 쓰는 곳   |
| ------------------------------------------------------------ | ------------------------------------------------------------ | --------- |
| `GET /api/home`                                              | `{ notices: Notice[], rankings: RankingRow[] }`, 각 최대 5개 | 메인      |
| `GET /api/notices?type=notice\|update\|event&page=0&size=10` | `PageResult<Notice>`, type 생략 시 전체                      | 소식 목록 |
| `GET /api/notices/:id`                                       | `Notice & { content }`, 없는 글·예약 글 404                  | 소식 상세 |
| `GET /api/rankings?page=0&size=20`                           | `PageResult<RankingRow>`                                     | 랭킹      |

`Notice`는 `{ id, type, title, publishedAt }`, `RankingRow`는 `{ rank, playerId, nickname, escapes, matches }`다. `PageResult<T>`는 `{ items: T[], page, size, totalElements, totalPages }`다. API의 page는 0부터, 화면 URL의 page는 1부터 시작한다. size는 1~50이다. 공지는 공개일·ID 내림차순, 랭킹은 탈출 횟수 내림차순이며 동률은 공동 순위다. 같은 순위에서는 playerId 순으로 고정한다.

공지·랭킹은 DB에서 조회하고, 데이터가 없으면 빈 목록을 표시한다. 샘플 공지·플레이 기록은 자동으로 만들지 않는다. 관리자(`user.admin`)에게만 공지 작성(`/notices/write`)과 상세의 수정·삭제가 보인다. 갤러리(`/gallery`)는 예전 미디어 페이지를 합친 것으로 공식 스크린샷과 회원이 올린 스크린샷·팬아트(이미지 하나 + 한두 문장)를 전체/스크린샷/팬아트로 보여 주고 누르면 확대한다. `/media`는 갤러리로 넘긴다. 없는 주소는 게임 분위기의 404 페이지(`NotFound`)로 간다. 자유게시판은 `/board`(목록, 본문 첫 이미지 썸네일), `/board/:id`(상세·댓글·글/댓글 좋아요, 본문 중간 이미지), `/board/write`, `/board/:id/edit`이다. 비로그인도 목록·상세는 볼 수 있고, 글쓰기·수정 주소(버튼·직접 입력 모두)와 좋아요는 안내 화면 없이 `/login`으로 보낸다. 글쓰기·수정 주소에서 넘어온 경우 로그인·회원가입을 마치면 그 주소로 돌아간다(`location.state.from`). 글쓰기 내용 칸에 이미지를 끌어다 놓거나 붙여넣으면 올린 뒤 커서 위치에 `![](url)` 한 줄을 넣고(`ImageTextArea`), 상세는 그 줄만 이미지로 바꿔 보여 준다(`splitContent`, `/board/images/` 주소만). 자유게시판 글은 이미지가 있어도 갤러리에 나오지 않는다. 상세에서 좋아요·댓글 작성·수정·삭제는 글을 다시 불러오지 않고 받은 응답으로 화면 상태만 바꾼다. 좋아요는 누르는 즉시 숫자를 바꾸고 실패하면 되돌린다(낙관적 갱신). 버튼 표시는 편의일 뿐이고 권한은 서버가 확인한다. API는 `backend/README.md`의 공지 작성·자유게시판 절, 호출 함수는 `src/lib/site.ts`의 `siteApi`·`boardApi`. 랭킹 데이터는 게임이 판마다 보내는 결과(`POST /api/game/results`, `backend/README.md`)로 쌓인다.

인증 API: `POST /api/auth/login` `{ email, password }`, `POST /api/auth/signup` `{ email, nickname, password }` → `{ token, user: { id, nickname, admin } }`. 틀린 비밀번호는 401, 중복 이메일·닉네임은 409, 잘못된 입력은 400이다. `GET /api/auth/me`는 토큰의 사용자(만료·없음 401), `POST /api/auth/logout`은 서버 세션을 지운다(204). 사이트는 시작할 때 `/auth/me`로 저장된 로그인이 유효한지 확인한다. GAME START(`useGameLaunch`)는 로그인 상태면 `POST /api/auth/launch-code`로 1회용 코드를 받아 `phonebooth://play?code=`로 게임을 켠다. 로그인하지 않았거나 코드를 못 받으면 코드 없이 켜고 게임은 게스트로 시작한다. 전적 상세의 `playerId`가 null이면 게스트라 개인 전적 링크를 걸지 않는다.

토큰은 `localStorage`(`lib/authStorage.ts`)에 두고 모든 요청에 `Authorization: Bearer`로 붙인다.

문구·이미지 목록·배포 정보·실행 스킴은 `src/content.ts`, 페이지는 `src/pages/`, 구역별 컴포넌트는 `src/components/`, 공용 UI는 `src/components/ui/`에 있다. 상세 페이지는 `Page`, 페이지 안 구역은 `Section`, 버튼은 `Button`/`ButtonLink`, 폼 입력은 `Field`, 빈 목록은 `EmptyState`, 목록 이동은 `Pagination`을 사용한다.

색·폰트 토큰은 `src/index.css`의 `@theme`이며 게임 UI 에셋을 따른다: 강조색 `#88322C`(`ember`), 영문 제목 Special Elite(`font-display`), 본문 나눔고딕(`font-sans`). 폰트는 `Assets/_Project/UI/Fonts`의 원본을 웹용 woff2로 줄인 것이고(`public/fonts/`, OFL), 스크린샷은 `docs/development/images`의 실제 플레이 화면을 WebP로 변환한 것이다(`public/media/`). 목업 데이터는 쓰지 않는다. Prettier가 Tailwind 클래스 순서를 정렬한다.

게임 파일이 공개되면 `src/content.ts`의 `release.downloadUrl`에 주소를 넣으면 다운로드 버튼이 활성화된다.

## 설치

Node.js 22.13 이상과 npm이 필요하다.

```powershell
cd frontend
npm ci
```

## 실행

```powershell
npm run dev       # http://localhost:5173
npm run build     # tsc -b && vite build, 결과는 dist/
npm test          # 별도 페이지 렌더링·메뉴·페이지 이동·소식 링크 검사
npm run preview   # 빌드 결과 미리보기
```

## 코드 검사

ESLint 10(typescript-eslint, React Hooks, React Refresh, Prettier)과 Prettier(+Tailwind 클래스 정렬 플러그인)를 사용한다.
규칙은 `eslint.config.js`, 양식은 `.prettierrc.json`에 있다.

```powershell
npm run lint       # 검사. 경고도 오류로 본다
npm run lint:fix   # Prettier 적용 후 eslint --fix
```

Git 훅이 커밋·푸시 때 같은 검사를 실행한다. 커밋 때는 자동 수정 후 재검사하고, 남은 오류가 있으면 중단한다.
동작과 한계는 `docs/development/code-quality.md`의 Java·TypeScript 검사 절을 본다.
GitLab CI는 `frontend/` 변경 MR에서 `npm ci`·lint·test·build와 Docker 이미지 빌드를 확인한다. 페이지 검사는 실제 브라우저 대신 React 렌더링으로 경로·링크·목록 동작을 검증한다. 화면 배치와 실제 마우스·키보드 조작 확인은 별도로 수행한다.

## 배포

`develop` 머지 시 CI가 `Dockerfile`(Nginx + `dist/` + `nginx/default.conf`)로 이미지를 만들어 EC2 Docker Compose의 `web` 서비스(80 포트)에 올린다.
절차와 되돌리기는 `docs/development/deployment.md`를 본다.

React 화면 경로를 추가하거나 바꿀 때는 `src/App.tsx`와 `nginx/default.conf`의 화면 경로도 함께 갱신한다. 운영 Nginx는 `/media`와 `/media/`를 `/gallery`로 보내고, 등록되지 않은 화면 주소에는 안내 페이지를 HTTP 404로 제공한다.

설치본 버전은 `/downloads/releases.win.json`에서 고른다. 다운로드 화면의 크기는 사용자가 받는 `PhoneBooth-win-Setup.exe`의 HEAD 응답에서 읽는다.
