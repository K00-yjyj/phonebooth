import type { RankingRow } from '../lib/site';

export function RankingTable({
  items,
  compact = false,
}: {
  items: RankingRow[];
  compact?: boolean;
}) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full text-left text-sm">
        <caption className="sr-only">최고 도달 단계와 탈출 횟수에 따른 플레이어 순위</caption>
        <thead className="text-fog border-b border-white/10 text-xs">
          <tr>
            <th scope="col" className="px-4 py-3">
              순위
            </th>
            <th scope="col" className="px-4 py-3">
              닉네임
            </th>
            <th scope="col" className="px-4 py-3 text-right whitespace-nowrap">
              최고 단계
            </th>
            <th scope="col" className="px-4 py-3 text-right whitespace-nowrap">
              탈출
            </th>
            {!compact && (
              <th scope="col" className="px-4 py-3 text-right whitespace-nowrap">
                플레이
              </th>
            )}
          </tr>
        </thead>
        <tbody className="divide-y divide-white/5">
          {items.map((row) => (
            <tr key={row.playerId}>
              <td className="font-display text-ember-light px-4 py-3">{row.rank}</td>
              <td className="max-w-40 truncate px-4 py-3">{row.nickname}</td>
              <td className="px-4 py-3 text-right tabular-nums">
                {row.bestStage > 0 ? `${row.bestStage}단계` : '-'}
              </td>
              <td className="px-4 py-3 text-right tabular-nums">{row.escapes}</td>
              {!compact && (
                <td className="text-fog px-4 py-3 text-right tabular-nums">{row.matches}</td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
