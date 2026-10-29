import { useCallback, useMemo, useState, type ReactNode } from 'react';
import { api } from './api';
import { AuthContext, type Credentials, type SignupInput } from './authContext';
import { clearSession, readUser, saveSession, type AuthUser } from './authStorage';

type SessionResponse = { token: string; user: AuthUser };

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthUser | null>(() => readUser());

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
    clearSession();
    setUser(null);
  }, []);

  const value = useMemo(() => ({ user, login, signup, logout }), [user, login, signup, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
