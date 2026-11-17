import { Link } from 'react-router-dom';
import { useAuth } from '../lib/authContext';
import { useLoginReturn } from '../hooks/useLoginReturn';

// 포털 상단의 계정 영역. 로그인 전에는 로그인·회원가입, 후에는 닉네임·로그아웃.
export function TopBar() {
  const loginReturn = useLoginReturn();
  const { user, logout } = useAuth();

  return (
    <div className="text-fog shrink-0 border-b border-white/5 bg-black/60 text-xs">
      <div className="mx-auto flex max-w-7xl items-center justify-end gap-4 px-4 py-1.5 sm:px-6">
        {user ? (
          <>
            <span>
              <strong className="text-bone">{user.nickname}</strong> 님
            </span>
            <button type="button" onClick={logout} className="hover:text-bone">
              로그아웃
            </button>
          </>
        ) : (
          <>
            <Link to="/login" state={loginReturn} className="hover:text-bone">
              로그인
            </Link>
            <Link to="/signup" state={loginReturn} className="hover:text-bone">
              회원가입
            </Link>
          </>
        )}
      </div>
    </div>
  );
}
