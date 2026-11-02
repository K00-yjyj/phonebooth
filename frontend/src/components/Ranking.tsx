import { useSearchParams } from 'react-router-dom';
import { useApi } from '../hooks/useApi';
import { pageIndex, siteApi } from '../lib/site';
import { RankingTable } from './RankingTable';
import { EmptyState } from './ui/EmptyState';
import { Pagination } from './ui/Pagination';

export function Ranking() {
  const [params] = useSearchParams();
  const page = pageIndex(params);
  const state = useApi(() => siteApi.rankings(page), [page]);

  return (
    <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
      <div className="border-line bg-surface overflow-hidden rounded-lg border" aria-live="polite">
        {state.status === 'loading' && <p className="text-fog p-8 text-sm">불러오는 중…</p>}
        {state.status === 'error' && (
          <EmptyState title="랭킹을 불러오지 못했습니다." detail={state.error.message} />
        )}
        {state.status === 'ready' &&
          (state.data.items.length ? (
            <RankingTable items={state.data.items} />
          ) : (
            <EmptyState
              title={page > 0 ? '해당 페이지에 기록이 없습니다.' : '아직 집계된 기록이 없습니다.'}
              detail="플레이 기록이 등록되면 순위가 표시됩니다."
            />
          ))}
      </div>
      <p className="text-fog mt-4 text-xs">
        최고 단계와 탈출 횟수가 모두 같으면 같은 순위로 표시됩니다.
      </p>
      {state.status === 'ready' && <Pagination page={page} totalPages={state.data.totalPages} />}
    </div>
  );
}
