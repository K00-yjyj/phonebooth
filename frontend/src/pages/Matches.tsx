import { Link, useSearchParams } from 'react-router-dom';
import { EmptyState } from '../components/ui/EmptyState';
import { Page } from '../components/ui/Page';
import { Pagination } from '../components/ui/Pagination';
import { useApi } from '../hooks/useApi';
import { formatDateTime, formatDuration, pageIndex, siteApi, type MatchSummary } from '../lib/site';

export function Matches() {
  const [params] = useSearchParams();
  const page = pageIndex(params);
  const state = useApi(() => siteApi.matches(page), [page]);

  return (
    <Page
      title="전적"
      lead="최근 판부터 한 판씩 기록합니다. 판을 누르면 함께한 팀원의 결과를 볼 수 있습니다."
    >
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        <div
          className="border-line bg-surface overflow-hidden rounded-lg border"
          aria-live="polite"
        >
          {state.status === 'loading' && <p className="text-fog p-8 text-sm">불러오는 중…</p>}
          {state.status === 'error' && (
            <EmptyState title="전적을 불러오지 못했습니다." detail={state.error.message} />
          )}
          {state.status === 'ready' &&
            (state.data.items.length ? (
              <ul className="divide-y divide-white/5">
                {state.data.items.map((match) => (
                  <MatchRow key={match.matchId} match={match} />
                ))}
              </ul>
            ) : (
              <EmptyState
                title={page > 0 ? '해당 페이지에 기록이 없습니다.' : '아직 기록된 판이 없습니다.'}
                detail="게임에서 결과 화면까지 진행한 판이 기록됩니다."
              />
            ))}
        </div>
        {state.status === 'ready' && <Pagination page={page} totalPages={state.data.totalPages} />}
      </div>
    </Page>
  );
}

function MatchRow({ match }: { match: MatchSummary }) {
  const others = match.players - 1;
  return (
    <li>
      <Link
        to={`/matches/${encodeURIComponent(match.matchId)}`}
        className="group flex flex-wrap items-center gap-x-5 gap-y-2 px-4 py-4 sm:flex-nowrap sm:px-6"
      >
        <span
          className={`w-20 shrink-0 rounded px-2 py-1 text-center text-xs font-semibold whitespace-nowrap ${
            match.success ? 'bg-emerald-500/15 text-emerald-300' : 'bg-ember/15 text-ember-light'
          }`}
        >
          {match.success ? '탈출 성공' : '탈출 실패'}
        </span>
        <span className="min-w-0 flex-1">
          <span className="group-hover:text-ember-light block truncate font-semibold transition">
            {match.hostNickname}
            {others > 0 && <span className="text-fog font-normal"> 외 {others}명</span>}
          </span>
          <span className="text-fog mt-1 block text-xs">
            {match.players}인 · 탈출 {match.escaped}명
            {match.difficulty !== null && ` · 난이도 ${match.difficulty}`}
          </span>
        </span>
        <span className="text-fog shrink-0 text-right text-xs tabular-nums">
          <span className="text-bone/80 block">{formatDuration(match.seconds)}</span>
          <time dateTime={match.playedAt}>{formatDateTime(match.playedAt)}</time>
        </span>
      </Link>
    </li>
  );
}
