import { useState, type FormEvent, type ReactNode } from 'react';
import { Link, Navigate, useLocation, useNavigate } from 'react-router-dom';
import { Button } from '../components/ui/Button';
import { ApiError } from '../lib/api';
import { useAuth } from '../lib/authContext';

// 로그인·회원가입 공통 틀. 제출 중 상태와 서버 오류 표시를 한곳에서 처리한다.
export function AuthPage({
  title,
  submitLabel,
  footer,
  onSubmit,
  children,
}: {
  title: string;
  submitLabel: string;
  footer: ReactNode;
  onSubmit: (form: FormData) => Promise<void>;
  children: ReactNode;
}) {
  const navigate = useNavigate();
  const location = useLocation();
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { user } = useAuth();

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setPending(true);
    setError(null);
    try {
      await onSubmit(new FormData(event.currentTarget));
      // 로그인이 필요해 넘어온 경우(state.from) 원래 가려던 주소로 돌려보낸다.
      const from = (location.state as { from?: string } | null)?.from;
      navigate(from ?? '/', { replace: !!from });
    } catch (cause) {
      if (cause instanceof ApiError && cause.isNotImplemented) {
        setError('아직 준비되지 않은 기능입니다. 곧 열립니다.');
      } else {
        setError(cause instanceof Error ? cause.message : '요청에 실패했습니다.');
      }
    } finally {
      setPending(false);
    }
  };

  // 이미 로그인한 채로 들어오면(뒤로 가기·주소 입력) 폼 대신 가려던 곳으로 보낸다. 제출 중에는 handleSubmit이 보낸다.
  if (user && !pending) {
    const from = (location.state as { from?: string } | null)?.from;
    return <Navigate to={from ?? '/'} replace />;
  }

  return (
    <main className="flex min-h-svh items-center justify-center px-4 pt-32 pb-16">
      <form
        onSubmit={handleSubmit}
        className="border-line bg-surface w-full max-w-sm rounded-xl border p-7 sm:p-9"
      >
        <h1 className="font-display text-center text-3xl tracking-tight">{title}</h1>
        <div className="mt-7 space-y-4">{children}</div>
        {error && (
          <p role="alert" className="text-ember-light mt-4 text-sm">
            {error}
          </p>
        )}
        <Button type="submit" disabled={pending} className="mt-7 w-full">
          <span className="nudge-r">{pending ? '처리 중…' : submitLabel}</span>
        </Button>
        <p className="text-fog mt-5 text-center text-sm">{footer}</p>
        <p className="text-fog mt-2 text-center text-xs">
          <Link to="/" className="hover:text-bone">
            ← 홈으로
          </Link>
        </p>
      </form>
    </main>
  );
}
