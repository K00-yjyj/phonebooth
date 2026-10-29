# 프런트엔드

React 19 + Vite 8 + TypeScript 5.9 + Tailwind CSS 4 + React Router 7로 만든 PHONE BOOTH 공식 사이트다.
온라인 게임 포털 구성이다: 상단 계정 바(로그인·회원가입), 게임 메뉴, **게임 시작**(설치된 게임을 `phonebooth://play` 스킴으로 실행, 실패 시 다운로드 안내), 키 비주얼, 공지·업데이트·이벤트, 게임 소개, 스크린샷, 랭킹, 가이드, 다운로드, FAQ. 모바일·태블릿·데스크톱 반응형.

## 백엔드 연동

`src/lib/api.ts`의 `api.get/post`만 써서 같은 도메인의 `/api/`를 호출한다(서버는 Nginx가, 개발은 Vite 프록시가 `localhost:8080`으로 넘긴다). 목록은 `useApi` 훅으로 불러오고, 백엔드에 아직 없는 API(404)는 가짜 데이터 대신 `EmptyState`를 보여 준다.

사이트가 기대하는 API(백엔드 구현 시 이 계약을 맞추거나 해당 파일의 타입을 고친다):

| API                                                     | 응답                                     | 쓰는 곳                           |
| ------------------------------------------------------- | ---------------------------------------- | --------------------------------- |
| `GET /api/notices?type=notice\|update\|event`           | `{ id, type, title, publishedAt }[]`     | `components/NoticeBoard.tsx`      |
| `GET /api/rankings`                                     | `{ rank, nickname, escapes, matches }[]` | `components/Ranking.tsx`          |
| `POST /api/auth/login` `{ email, password }`            | `{ token, user: { id, nickname } }`      | `lib/auth.tsx`, `pages/Login.tsx` |
| `POST /api/auth/signup` `{ email, nickname, password }` | 위와 같음                                | `pages/Signup.tsx`                |

토큰은 `localStorage`(`lib/authStorage.ts`)에 두고 모든 요청에 `Authorization: Bearer`로 붙인다.

문구·이미지 목록·배포 정보·실행 스킴은 `src/content.ts`, 페이지는 `src/pages/`(`Home`, `Login`, `Signup`), 구역별 컴포넌트는 `src/components/`, 공용 UI(`Section`, `Button`, `buttonClass`, `Field`, `EmptyState`)는 `src/components/ui/`에 있다. 새 구역은 `Section`으로, 버튼은 `Button`/`ButtonLink`, 폼 입력은 `Field`, 빈 목록은 `EmptyState`로 만든다.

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
GitLab CI는 `frontend/` 변경 MR에서 `npm ci`·lint·build와 Docker 이미지 빌드를 확인한다.

## 배포

`develop` 머지 시 CI가 `Dockerfile`(Nginx + `dist/` + `nginx/default.conf`)로 이미지를 만들어 EC2 Docker Compose의 `web` 서비스(80 포트)에 올린다.
절차·되돌리기는 `docs/development/deployment.md`를 본다. 게임 파일 다운로드 링크는 파일 위치가 정해지면 `src/App.tsx`의 다운로드 구역에 연결한다.
