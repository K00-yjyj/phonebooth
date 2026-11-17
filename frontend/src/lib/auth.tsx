import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { api, ApiError, SESSION_EXPIRED } from './api';
import { AuthContext, type Credentials, type SignupInput } from './authContext';
import { clearSession, readToken, readUser, saveSession, type AuthUser } from './authStorage';

type SessionResponse = { token: string; user: AuthUser };

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthUser | null>(() => readUser());

  // 저장된 토큰이 만료·로그아웃됐으면(401) 로그인 표시를 지운다. 서버 연결 실패는 그대로 둔다.
  useEffect(() => {
    const token = readToken();
    if (!token) {
      return;
    }
    api
      .get<AuthUser>('/auth/me')
      .then((current) => {
        saveSession(token, current);
        setUser(current);
      })
      .catch((cause: unknown) => {
        if (cause instanceof ApiError && cause.status === 401) {
          clearSession();
          setUser(null);
        }
      });
  }, []);

  // 사용 중 다른 요청이 401을 받으면(토큰 만료) 바로 로그아웃 상태로 바꾼다.
  useEffect(() => {
    const expire = () => {
      clearSession();
      setUser(null);
    };
    window.addEventListener(SESSION_EXPIRED, expire);
    return () => window.removeEventListener(SESSION_EXPIRED, expire);
  }, []);

  const login = useCallback(async (input: Credentials) => {
    const session = await api.post<SessionResponse>('/auth/login', input);
    saveSession(session.token, session.user);
    setUser(session.user);
  }, []);

  const signup = useCallback(async (input: SignupInput) => {
    const session = await api.post<SessionResponse>('/auth/signup', input);
    saveSession(session.token, session.user);
    setUser(session.user);
  }, []);

  const logout = useCallback(() => {
    // 서버 세션 삭제가 실패해도 화면에서는 바로 로그아웃한다.
    api.post<void>('/auth/logout', {}).catch(() => {});
    clearSession();
    setUser(null);
  }, []);

  const value = useMemo(() => ({ user, login, signup, logout }), [user, login, signup, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
