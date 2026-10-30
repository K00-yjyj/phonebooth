import { useEffect, useState } from 'react';
import { ApiError } from '../lib/api';

type State<T> =
  { status: 'loading' } | { status: 'ready'; data: T } | { status: 'error'; error: ApiError };

// 화면에서 목록을 불러올 때 쓴다. 백엔드가 아직 없는 기능(404)은 error.isNotImplemented 로 구분한다.
// deps가 바뀌면 결과를 버리고 다시 불러온다. 결과는 요청 키와 함께 저장해 이전 요청 결과를 섞지 않는다.
export function useApi<T>(load: () => Promise<T>, deps: unknown[] = []): State<T> {
  const key = JSON.stringify(deps);
  const [result, setResult] = useState<{ key: string; state: State<T> } | null>(null);

  useEffect(() => {
    let cancelled = false;
    load().then(
      (data) => {
        if (!cancelled) {
          setResult({ key, state: { status: 'ready', data } });
        }
      },
      (error: unknown) => {
        if (!cancelled) {
          setResult({
            key,
            state: {
              status: 'error',
              error: error instanceof ApiError ? error : new ApiError(0, String(error)),
            },
          });
        }
      },
    );
    return () => {
      cancelled = true;
    };
    // load는 호출마다 새 함수라 deps 키로만 다시 실행한다.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key]);

  return result && result.key === key ? result.state : { status: 'loading' };
}
