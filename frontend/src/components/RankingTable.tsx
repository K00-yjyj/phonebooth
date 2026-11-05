import { Link, useSearchParams } from 'react-router-dom';
import {
  escapeRate,
  formatDuration,
  type RankingOrdering,
  type RankingRow,
  type RankingSort,
} from '../lib/site';

// 머리글을 누르면 내림차순 → 오름차순 → 기본(순위) 순으로 바뀐다. 순위 열은 오름차순이 먼저다.
function nextOrdering(current: RankingOrdering, sort: RankingSort): RankingOrdering | null {
  const first = sort === 'rank' ? 'asc' : 'desc';
  if (current.sort !== sort) return { sort, order: first };
  if (current.order === first) return { sort, order: first === 'asc' ? 'desc' : 'asc' };
  return null;
}

export function RankingTable({
  items,
  compact = false,
  ordering,
}: {
  items: RankingRow[];
  compact?: boolean;
  // 정렬 가능한 표(랭킹 페이지)에서만 넘긴다. 메인 화면의 축약 표는 머리글이 글자만이다.
  ordering?: RankingOrdering;
}) {
  const [params] = useSearchParams();
  const head = 'px-4 py-3 text-right whitespace-nowrap';
  const cell = 'px-4 py-3 text-right tabular-nums';

  const sortHeader = (sort: RankingSort, label: string, className: string) => {
    if (!ordering) {
      return (
        <th scope="col" className={className}>
          {label}
        </th>
      );
    }
    const active = ordering.sort === sort;
    const next = nextOrdering(ordering, sort);
    const query = new URLSearchParams(params);
    query.delete('page');
    if (next) {
      query.set('sort', next.sort);
      query.set('order', next.order);
    } else {
      query.delete('sort');
      query.delete('order');
    }
    const search = query.toString();
    return (
      <th
        scope="col"
        className={className}
        aria-sort={active ? (ordering.order === 'asc' ? 'ascending' : 'descending') : 'none'}
      >
        <Link
          to={search ? `?${search}` : '?'}
          className={`hover:text-ember-light transition ${active ? 'text-bone' : ''}`}
        >
          {label}
          {active && (ordering.order === 'asc' ? ' ▲' : ' ▼')}
        </Link>
      </th>
    );
  };
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-left text-sm">
        <caption className="sr-only">최고 도달 단계와 탈출 횟수에 따른 플레이어 순위</caption>
        <thead className="text-fog border-b border-white/10 text-xs">
          <tr>
            {sortHeader('rank', '순위', 'px-4 py-3 whitespace-nowrap')}
            <th scope="col" className="px-4 py-3">
              닉네임
            </th>
            {sortHeader('bestStage', '최고 단계', head)}
            {sortHeader('escapes', '탈출', head)}
            {!compact && (
              <>
                {sortHeader('escapeRate', '탈출률', head)}
                {sortHeader('deaths', '사망', head)}
                {sortHeader('matches', '플레이', head)}
                {sortHeader('seconds', '플레이 시간', head)}
              </>
            )}
          </tr>
        </thead>
        <tbody className="divide-y divide-white/5">
          {items.map((row) => (
            <tr key={row.playerId}>
              <td className="font-display text-ember-light px-4 py-3">{row.rank}</td>
              <td className="max-w-40 truncate px-4 py-3">
                <Link
                  to={`/players/${encodeURIComponent(row.playerId)}`}
                  className="hover:text-ember-light transition"
                >
                  {row.nickname}
                </Link>
              </td>
              <td className={cell}>{row.bestStage > 0 ? `${row.bestStage}단계` : '-'}</td>
              <td className={cell}>{row.escapes}</td>
              {!compact && (
                <>
                  <td className={cell}>{escapeRate(row.escapes, row.matches)}</td>
                  <td className={`${cell} text-fog`}>{row.deaths}</td>
                  <td className={`${cell} text-fog`}>{row.matches}</td>
                  <td className={`${cell} text-fog`}>{formatDuration(row.seconds)}</td>
                </>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
