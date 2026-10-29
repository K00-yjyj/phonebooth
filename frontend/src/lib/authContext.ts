import { createContext, useContext } from 'react';
import type { AuthUser } from './authStorage';

// 백엔드 인증 API 계약. 구현할 때 이 형태를 맞추거나 여기만 고친다.
export type Credentials = { email: string; password: string };
export type SignupInput = Credentials & { nickname: string };

export type AuthContextValue = {
  user: AuthUser | null;
  login: (input: Credentials) => Promise<void>;
  signup: (input: SignupInput) => Promise<void>;
  logout: () => void;
};

export const AuthContext = createContext<AuthContextValue | null>(null);

export function useAuth() {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth는 AuthProvider 안에서만 쓸 수 있습니다.');
  }
  return context;
}
