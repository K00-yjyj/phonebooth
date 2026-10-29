// 로그인 토큰·사용자 정보를 브라우저에 보관한다. 백엔드 인증 API가 생기면 그대로 쓴다.
const TOKEN_KEY = 'phonebooth.token';
const USER_KEY = 'phonebooth.user';

export type AuthUser = { id: string; nickname: string };

export function readToken(): string | null {
  try {
    return localStorage.getItem(TOKEN_KEY);
  } catch {
    return null;
  }
}

export function readUser(): AuthUser | null {
  try {
    const raw = localStorage.getItem(USER_KEY);
    return raw ? (JSON.parse(raw) as AuthUser) : null;
  } catch {
    return null;
  }
}

export function saveSession(token: string, user: AuthUser) {
  localStorage.setItem(TOKEN_KEY, token);
  localStorage.setItem(USER_KEY, JSON.stringify(user));
}

export function clearSession() {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(USER_KEY);
}
