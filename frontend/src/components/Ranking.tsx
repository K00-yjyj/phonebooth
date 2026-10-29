import { useApi } from '../hooks/useApi';
import { api } from '../lib/api';
import { EmptyState } from './ui/EmptyState';
import { Section } from './ui/Section';

// 백엔드 계약: GET /api/rankings → RankingRow[] (탈출 횟수 순)
export type RankingRow = { rank: number; nickname: string; escapes: number; matches: number };

export function Ranking() {
  const state = useApi(() => api.get<RankingRow[]>('/rankings'));

  return (
    <Section
      id="ranking"
      eyebrow="랭킹"
      title="탈출 랭킹"
      lead="살아서 엘리베이터에 탄 횟수 순입니다."
    >
      <div className="border-line bg-surface mt-8 overflow-hidden rounded-lg border">
        {state.status === 'loading' && <p className="text-fog p-8 text-sm">불러오는 중…</p>}
        {state.status === 'error' && (
          <EmptyState
            title={
              state.error.isNotImplemented
                ? '아직 집계된 기록이 없습니다.'
                : '랭킹을 불러오지 못했습니다.'
            }
            detail={
              state.error.isNotImplemented ? '첫 탈출자가 여기에 오릅니다.' : state.error.message
            }
          />
        )}
        {state.status === 'ready' &&
          (state.data.length === 0 ? (
            <EmptyState
              title="아직 집계된 기록이 없습니다."
              detail="첫 탈출자가 여기에 오릅니다."
            />
          ) : (
            <table className="w-full text-sm">
              <thead className="bg-ink/60 text-fog text-left text-xs tracking-widest uppercase">
                <tr>
                  <th className="px-5 py-3">순위</th>
                  <th className="px-5 py-3">닉네임</th>
                  <th className="px-5 py-3 text-right">탈출</th>
                  <th className="px-5 py-3 text-right">판 수</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-white/5">
                {state.data.map((row) => (
                  <tr key={row.rank}>
                    <td className="font-display text-ember-light px-5 py-3">{row.rank}</td>
                    <td className="px-5 py-3">{row.nickname}</td>
                    <td className="px-5 py-3 text-right">{row.escapes}</td>
                    <td className="text-fog px-5 py-3 text-right">{row.matches}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          ))}
      </div>
    </Section>
  );
}
