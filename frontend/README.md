# 프런트엔드

React 19 + Vite 8 + TypeScript 5.9 + Tailwind CSS 4로 만든 게임 소개 사이트다. 내비게이션·히어로·특징(기획 네 기둥)·플레이 흐름·다운로드(준비 중)·실행 환경을 한 페이지에 반응형으로 보여 준다. 백엔드 연동은 아직 없다.

문구는 `src/content.ts`, 구역별 컴포넌트는 `src/components/`에 있다. 색·폰트 토큰은 `src/index.css`의 `@theme`(게임 UI 강조색 `#88322C` = `ember`)이며 Tailwind 클래스로 쓴다. Prettier가 클래스 순서를 정렬한다.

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
