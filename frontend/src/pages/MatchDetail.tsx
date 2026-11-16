import { Link, useParams } from 'react-router-dom';
import { EmptyState } from '../components/ui/EmptyState';
import { Page } from '../components/ui/Page';
import { useApi } from '../hooks/useApi';
import {
  formatDateTime,
  formatDuration,
  formatPlayerStats,
  formatVersion,
  outcomeLabels,
  siteApi,
  stageReached,
  titleLabel,
  type StageRecord,
} from '../lib/site';

const outcomeColors = {
  escaped: 'text-emerald-300',
  dead: 'text-ember-light',
  leftBehind: 'text-fog',
} as const;

export function MatchDetail() {
  const { id = '' } = useParams();
  const state = useApi(() => siteApi.game(id), [id]);

  return (
    <Page title="전적 상세">
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        {state.status === 'loading' && <p className="text-fog py-12">불러오는 중…</p>}
        {state.status === 'error' && (
          <EmptyState
            title={
              state.error.status === 404
                ? '게임 기록을 찾을 수 없습니다.'
                : '전적을 불러오지 못했습니다.'
            }
            detail={state.error.status === 404 ? undefined : state.error.message}
          />
        )}
        {state.status === 'ready' && (
          <>
            <section className="border-line bg-surface rounded-lg border p-5 sm:p-6">
              <p className="text-ember-light text-sm font-semibold">
                {stageReached(state.data.game.stage)}
              </p>
              <h2 className="mt-1 text-xl font-bold">{state.data.game.hostNickname}의 게임</h2>
              {/* 정보가 5칸이라 4열이면 1칸만 내려간다. 넓은 화면은 한 줄 5열, 좁은 화면은 시작 시각을 한 줄로 두고 2열 2줄. */}
              <dl className="text-fog mt-5 grid grid-cols-2 gap-x-6 gap-y-3 text-sm lg:grid-cols-5">
                <Fact
                  label="시작 시각"
                  value={formatDateTime(state.data.game.playedAt)}
                  className="col-span-2 lg:col-span-1"
                />
                <Fact label="총 플레이 시간" value={formatDuration(state.data.game.seconds)} />
                <Fact label="인원" value={`${state.data.game.players}인`} />
                <Fact label="진행 단계" value={`${state.data.game.stages}단계`} />
                <Fact
                  label="게임 버전"
                  value={
                    state.data.game.version === null ? '-' : formatVersion(state.data.game.version)
                  }
                />
              </dl>
            </section>

            {state.data.stages.map((stage) => (
              <StageSection key={stage.matchId} stage={stage} />
            ))}
          </>
        )}
        {/* 글을 못 찾으면 안내가 가운데라 돌아가기 버튼도 가운데에 둔다. */}
        <div className={`mt-8 ${state.status === 'error' ? 'flex justify-center' : ''}`}>
          <Link to="/ranking?tab=games" className="text-fog hover:text-bone text-sm">
            ← 전적 목록
          </Link>
        </div>
      </div>
    </Page>
  );
}

function StageSection({ stage }: { stage: StageRecord }) {
  const missing = stage.players - stage.reported;
  const count = (outcome: string) =>
    stage.members.filter((member) => member.outcome === outcome).length;
  return (
    <section className="border-line bg-surface mt-6 overflow-hidden rounded-lg border">
      <header className="flex flex-wrap items-center gap-x-4 gap-y-1 border-b border-white/10 px-4 py-3 sm:px-6">
        <h3 className="font-semibold">{stage.stage === null ? '단계' : `${stage.stage}단계`}</h3>
        <span
          className={`text-xs font-semibold ${stage.success ? 'text-emerald-300' : 'text-ember-light'}`}
        >
          {stage.success ? `탈출 성공 (${stage.escaped}명)` : '탈출 실패'}
        </span>
        <span className="text-fog text-xs">
          {formatDuration(stage.seconds)}
          {stage.missionsTarget !== null &&
            ` · 수리 미션 ${stage.missionsCompleted ?? 0}/${stage.missionsTarget}`}
          {stage.version !== null && ` · ${formatVersion(stage.version)}`}
        </span>
        <span className="text-fog ml-auto text-xs">
          탈출 {count('escaped')} · 사망 {count('dead')} · 낙오 {count('leftBehind')}
        </span>
      </header>
      <table className="w-full text-left text-sm">
        <caption className="sr-only">이 단계에 참가한 팀원의 결과</caption>
        <tbody className="divide-y divide-white/5">
          {stage.members.map((member, index) => (
            <tr key={`${member.nickname}-${index}`}>
              <td className="max-w-48 truncate px-4 py-3 sm:px-6">
                {member.playerId === null ? (
                  <span className="text-fog">{member.nickname}</span>
                ) : (
                  <Link
                    to={`/players/${encodeURIComponent(member.playerId)}`}
                    className="hover:text-ember-light transition"
                  >
                    {member.nickname}
                  </Link>
                )}
                {member.host && (
                  <span className="border-ember/40 text-ember-light ml-2 rounded border pt-0.5 pr-[7px] pb-[3px] pl-1.5 text-[10px]">
                    방장
                  </span>
                )}
                {formatPlayerStats(member.stats) && (
                  <p className="text-fog mt-1 truncate text-xs">
                    {formatPlayerStats(member.stats)}
                  </p>
                )}
                {member.stats && member.stats.titles.length > 0 && (
                  <p className="mt-1 flex flex-wrap gap-1">
                    {member.stats.titles.map((kind) => (
                      <span
                        key={kind}
                        className="border-ember/40 text-ember-light rounded border px-1.5 py-0.5 text-[10px]"
                      >
                        {titleLabel(kind)}
                      </span>
                    ))}
                  </p>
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
      {missing > 0 && (
        <p className="text-fog border-t border-white/5 px-4 py-2 text-xs sm:px-6">
          결과 화면 전에 나간 팀원 {missing}명은 기록에 없습니다.
        </p>
      )}
    </section>
  );
}

function Fact({ label, value, className }: { label: string; value: string; className?: string }) {
  return (
    <div className={className}>
      <dt className="text-xs">{label}</dt>
      <dd className="text-bone/90 mt-1">{value}</dd>
    </div>
  );
}
