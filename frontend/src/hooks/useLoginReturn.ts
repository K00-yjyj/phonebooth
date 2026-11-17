import { useLocation } from 'react-router-dom';

// 로그인·회원가입 링크에 넘길 state. 로그인하면 AuthPage가 from(지금 보던 주소)으로 돌려보낸다.
// 로그인·회원가입 화면끼리 오갈 때는 처음 넘어온 from을 그대로 이어 간다.
export function useLoginReturn(): { from: string } | undefined {
  const { pathname, search, hash, state } = useLocation();
  if (pathname === '/login' || pathname === '/signup') {
    return (state as { from?: string } | null)?.from ? (state as { from: string }) : undefined;
  }
  return { from: `${pathname}${search}${hash}` };
}
