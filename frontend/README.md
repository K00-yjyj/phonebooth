# 프런트엔드

React/Vite TypeScript 앱의 린트 기반만 준비한 상태다. 앱 코드(`src/`, `tsconfig.json`, Vite 설정)는 아직 없다.

## 설치

Node.js 22.13 이상과 npm이 필요하다.

```powershell
cd frontend
npm ci
```

## 코드 검사

ESLint 10(typescript-eslint, React Hooks, React Refresh, Prettier)과 Prettier를 사용한다.
규칙은 `eslint.config.js`, 양식은 `.prettierrc.json`에 있다.

```powershell
npm run lint       # 검사. 경고도 오류로 본다
npm run lint:fix   # Prettier 적용 후 eslint --fix
```

Git 훅이 커밋·푸시 때 같은 검사를 실행한다. 커밋 때는 자동 수정 후 재검사하고, 남은 오류가 있으면 중단한다.
동작과 한계는 `docs/development/code-quality.md`의 Java·TypeScript 검사 절을 본다.
