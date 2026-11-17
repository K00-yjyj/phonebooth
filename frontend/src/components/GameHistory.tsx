import { Link, useSearchParams } from 'react-router-dom';
import { useApi } from '../hooks/useApi';
import {
  formatDateTime,
  formatDuration,
  formatVersion,
  pageIndex,
  siteApi,
  stageReached,
  type GameSummary,
} from '../lib/site';
import { EmptyState } from './ui/EmptyState';
import { Pagination } from './ui/Pagination';

// 랭킹 페이지의 전적 탭. 한 게임(이어진 단계들)이 한 줄이다.
export function GameHistory() {
  const [params] = useSearchParams();
  const page = pageIndex(params);
  const state = useApi(() => siteApi.games(page), [page]);

  return (
    <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
      <div className="border-line bg-surface overflow-hidden rounded-lg border" aria-live="polite">
        {state.status === 'loading' && <p className="text-fog p-8 text-sm">불러오는 중…</p>}
        {state.status === 'error' && (
          <EmptyState title="전적을 불러오지 못했습니다." detail={state.error.message} />
        )}
        {state.status === 'ready' &&
          (state.data.items.length ? (
            <ul className="divide-y divide-white/5">
              {state.data.items.map((game) => (
                <GameRow key={game.gameId} game={game} />
              ))}
            </ul>
          ) : (
            <EmptyState
              title={page > 0 ? '해당 페이지에 기록이 없습니다.' : '아직 기록된 게임이 없습니다.'}
              detail="게임에서 결과 화면까지 진행한 판이 기록됩니다."
            />
          ))}
      </div>
      {state.status === 'ready' && <Pagination page={page} totalPages={state.data.totalPages} />}
    </div>
  );
}

function GameRow({ game }: { game: GameSummary }) {
  const others = game.players - 1;
  return (
    <li>
      <Link
        to={`/matches/${encodeURIComponent(game.gameId)}`}
        className="group flex items-start gap-4 px-4 py-4 sm:items-center sm:gap-5 sm:px-6"
      >
        <span className="bg-ember/15 text-ember-light w-24 shrink-0 rounded px-2 py-1 text-center text-xs font-semibold whitespace-nowrap">
          {stageReached(game.stage)}
        </span>
        <span className="min-w-0 flex-1">
          <span className="group-hover:text-ember-light block truncate font-semibold transition">
            {game.hostNickname}
            {others > 0 && <span className="text-fog font-normal"> 외 {others}명</span>}
          </span>
          <span className="text-fog mt-1 block text-xs">
            {/* 좁은 화면에서 항목 중간이 아니라 항목 사이에서 줄이 바뀌게 한다. */}
            {[
              `${game.players}인`,
              `${game.stages}단계 진행`,
              `마지막 단계 탈출 ${game.escaped}명`,
              ...(game.version !== null ? [formatVersion(game.version)] : []),
            ].map((part, index, parts) => (
              <span key={part}>
                <span className="whitespace-nowrap">
                  {part}
                  {index < parts.length - 1 && ' ·'}
                </span>{' '}
              </span>
            ))}
          </span>
          {/* 모바일은 오른쪽 칸을 둘 자리가 없어 시간을 설명 아래로 내린다. */}
          <span className="text-fog mt-1 block text-xs tabular-nums sm:hidden">
            <span className="text-bone/80">{formatDuration(game.seconds)}</span> ·{' '}
            <time dateTime={game.playedAt} className="whitespace-nowrap">
              {formatDateTime(game.playedAt)}
            </time>
          </span>
        </span>
        <span className="text-fog hidden shrink-0 text-right text-xs tabular-nums sm:block">
          <span className="text-bone/80 block">{formatDuration(game.seconds)}</span>
          <time dateTime={game.playedAt}>{formatDateTime(game.playedAt)}</time>
        </span>
      </Link>
    </li>
  );
}
