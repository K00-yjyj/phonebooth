import { Link, useParams } from 'react-router-dom';
import { EmptyState } from '../components/ui/EmptyState';
import { Page } from '../components/ui/Page';
import { useApi } from '../hooks/useApi';
import { formatDateTime, formatDuration, outcomeLabels, siteApi } from '../lib/site';

const outcomeColors = {
  escaped: 'text-emerald-300',
  dead: 'text-ember-light',
  leftBehind: 'text-fog',
} as const;

export function MatchDetail() {
  const { id = '' } = useParams();
  const state = useApi(() => siteApi.match(id), [id]);

  return (
    <Page title="전적 상세">
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        {state.status === 'loading' && <p className="text-fog py-12">불러오는 중…</p>}
        {state.status === 'error' && (
          <EmptyState
            title={
              state.error.status === 404
                ? '판 기록을 찾을 수 없습니다.'
                : '전적을 불러오지 못했습니다.'
            }
            detail={state.error.status === 404 ? undefined : state.error.message}
          />
        )}
        {state.status === 'ready' && (
          <>
            <section className="border-line bg-surface rounded-lg border p-5 sm:p-6">
              <p
                className={`text-sm font-semibold ${
                  state.data.match.success ? 'text-emerald-300' : 'text-ember-light'
                }`}
              >
                {state.data.match.success ? '탈출 성공' : '탈출 실패'}
              </p>
              <h2 className="mt-1 text-xl font-bold">{state.data.match.hostNickname}의 판</h2>
              <dl className="text-fog mt-5 grid grid-cols-2 gap-x-6 gap-y-3 text-sm sm:grid-cols-4">
                <Fact label="플레이 시각" value={formatDateTime(state.data.match.playedAt)} />
                <Fact label="판 길이" value={formatDuration(state.data.match.seconds)} />
                <Fact
                  label="인원 · 탈출"
                  value={`${state.data.match.players}인 · ${state.data.match.escaped}명 탈출`}
                />
                <Fact
                  label="난이도"
                  value={
                    state.data.match.difficulty !== null ? String(state.data.match.difficulty) : '-'
                  }
                />
                <Fact
                  label="수리 미션"
                  value={
                    state.data.match.missionsTarget !== null
                      ? `${state.data.match.missionsCompleted ?? 0} / ${state.data.match.missionsTarget}`
                      : '-'
                  }
                />
                <Fact label="게임 버전" value={state.data.match.version ?? '-'} />
              </dl>
            </section>

            <section className="border-line bg-surface mt-6 overflow-hidden rounded-lg border">
              <table className="w-full text-left text-sm">
                <caption className="sr-only">이 판에 참가한 팀원의 결과</caption>
                <thead className="text-fog border-b border-white/10 text-xs">
                  <tr>
                    <th scope="col" className="px-4 py-3 sm:px-6">
                      닉네임
                    </th>
                    <th scope="col" className="px-4 py-3 text-right sm:px-6">
                      결과
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-white/5">
                  {state.data.members.map((member, index) => (
                    <tr key={`${member.nickname}-${index}`}>
                      <td className="max-w-48 truncate px-4 py-3 sm:px-6">
                        {member.nickname}
                        {member.host && (
                          <span className="border-ember/40 text-ember-light ml-2 rounded border px-1.5 py-0.5 text-[10px]">
                            방장
                          </span>
                        )}
                      </td>
                      <td
                        className={`px-4 py-3 text-right font-semibold sm:px-6 ${outcomeColors[member.outcome]}`}
                      >
                        {outcomeLabels[member.outcome]}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </section>
            {state.data.match.reported < state.data.match.players && (
              <p className="text-fog mt-3 text-xs">
                결과 화면 전에 나간 팀원 {state.data.match.players - state.data.match.reported}명은
                기록에 없습니다.
              </p>
            )}
          </>
        )}
        <Link to="/matches" className="text-fog hover:text-bone mt-8 inline-block text-sm">
          ← 전적 목록
        </Link>
      </div>
    </Page>
  );
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-xs">{label}</dt>
      <dd className="text-bone/90 mt-1">{value}</dd>
    </div>
  );
}
