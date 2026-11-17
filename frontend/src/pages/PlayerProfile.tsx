import type { ReactNode } from 'react';
import { Link, useParams } from 'react-router-dom';
import { EmptyState } from '../components/ui/EmptyState';
import { Page } from '../components/ui/Page';
import { useApi } from '../hooks/useApi';
import {
  escapeRate,
  formatDateTime,
  formatDistance,
  formatDuration,
  formatVersion,
  outcomeLabels,
  siteApi,
  stageReached,
  titleLabel,
  type PlayerProfile as Profile,
} from '../lib/site';

const outcomeColors = {
  escaped: 'text-emerald-300',
  dead: 'text-ember-light',
  leftBehind: 'text-fog',
} as const;

export function PlayerProfile() {
  const { id = '' } = useParams();
  const state = useApi(() => siteApi.player(id), [id]);

  return (
    <Page title="개인 전적">
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        {state.status === 'loading' && <p className="text-fog py-12">불러오는 중…</p>}
        {state.status === 'error' && (
          <EmptyState
            title={
              state.error.isMissing
                ? '플레이어 기록을 찾을 수 없습니다.'
                : '전적을 불러오지 못했습니다.'
            }
            detail={state.error.isMissing ? undefined : state.error.message}
          />
        )}
        {state.status === 'ready' && <ProfileView profile={state.data} />}
        {/* 글을 못 찾으면 안내가 가운데라 돌아가기 버튼도 가운데에 둔다. */}
        <div className={`mt-8 ${state.status === 'error' ? 'flex justify-center' : ''}`}>
          <Link to="/ranking" className="text-fog hover:text-bone text-sm">
            ← 랭킹
          </Link>
        </div>
      </div>
    </Page>
  );
}

function ProfileView({ profile }: { profile: Profile }) {
  const average = profile.matches > 0 ? Math.round(profile.seconds / profile.matches) : null;
  return (
    <>
      <section className="border-line bg-surface rounded-lg border p-5 sm:p-6">
        <p className="text-ember-light text-sm font-semibold">랭킹 {profile.rank}위</p>
        <h2 className="mt-1 text-2xl font-bold">{profile.nickname}</h2>
        <dl className="text-fog mt-6 grid grid-cols-2 gap-x-6 gap-y-4 text-sm sm:grid-cols-4">
          <Fact
            label="최고 도달 단계"
            value={profile.bestStage > 0 ? `${profile.bestStage}단계` : '-'}
          />
          <Fact label="탈출률" value={escapeRate(profile.escapes, profile.matches)} />
          <Fact
            label="탈출 · 사망 · 낙오"
            value={`${profile.escapes} · ${profile.deaths} · ${profile.leftBehind}`}
          />
          <Fact label="게임 · 판" value={`${profile.games}게임 · ${profile.matches}판`} />
          <Fact label="총 플레이 시간" value={formatDuration(profile.seconds)} />
          <Fact label="판 평균 시간" value={formatDuration(average)} />
          <Fact label="가장 긴 판" value={formatDuration(profile.longest)} />
          <Fact
            label="수행한 미션"
            value={totalText(profile.totals?.missionsDone, (n) => `${n}개`)}
          />
          <Fact label="받은 피격" value={totalText(profile.totals?.hits, (n) => `${n}회`)} />
          <Fact
            label="가장 오래 생존"
            value={totalText(profile.totals?.longestSurvival, formatDuration)}
          />
          <Fact label="걸은 거리" value={totalText(profile.totals?.distance, formatDistance)} />
          <Fact label="통화 시간" value={totalText(profile.totals?.callSeconds, formatDuration)} />
          <Fact
            label="부활 (받음 · 살려 줌)"
            value={`${totalText(profile.totals?.revived, (n) => `${n}회`)} · ${totalText(
              profile.totals?.revives,
              (n) => `${n}회`,
            )}`}
          />
          <Fact
            label="추격당함 · 흉내당함"
            value={`${totalText(profile.totals?.chased, (n) => `${n}회`)} · ${totalText(
              profile.totals?.mimicked,
              (n) => `${n}회`,
            )}`}
          />
          <Fact
            label="통화 중 사망"
            value={totalText(profile.totals?.diedInCall, (n) => `${n}판`)}
          />
          <Fact
            label="첫 플레이 · 최근 플레이"
            value={`${profile.firstPlayedAt ? formatDateTime(profile.firstPlayedAt) : '-'}\n${
              profile.lastPlayedAt ? formatDateTime(profile.lastPlayedAt) : '-'
            }`}
          />
        </dl>
      </section>

      <div className="mt-6 grid gap-6 lg:grid-cols-3">
        <Panel title="단계별 기록" className="lg:col-span-2">
          {profile.stages.length ? (
            <table className="w-full text-left text-sm">
              <thead className="text-fog border-b border-white/10 text-xs">
                <tr>
                  <th scope="col" className="px-4 py-3 sm:px-6">
                    단계
                  </th>
                  <th scope="col" className="px-4 py-3 text-right">
                    플레이
                  </th>
                  <th scope="col" className="px-4 py-3 text-right">
                    탈출
                  </th>
                  <th scope="col" className="px-4 py-3 text-right">
                    탈출률
                  </th>
                  <th scope="col" className="px-4 py-3 text-right sm:px-6">
                    최단 탈출
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-white/5">
                {profile.stages.map((stage) => (
                  <tr key={stage.stage}>
                    <td className="px-4 py-3 font-semibold sm:px-6">{stage.stage}단계</td>
                    <td className="px-4 py-3 text-right tabular-nums">{stage.plays}</td>
                    <td className="px-4 py-3 text-right tabular-nums">{stage.escapes}</td>
                    <td className="px-4 py-3 text-right tabular-nums">
                      {escapeRate(stage.escapes, stage.plays)}
                    </td>
                    <td className="text-fog px-4 py-3 text-right tabular-nums sm:px-6">
                      {formatDuration(stage.fastest)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          ) : (
            <EmptyState title="단계 기록이 없습니다." />
          )}
        </Panel>

        <Panel title="자주 함께한 팀원">
          {profile.teammates.length ? (
            <ul className="divide-y divide-white/5">
              {profile.teammates.map((mate) => (
                <li key={mate.playerId} className="flex items-center px-4 py-3 text-sm sm:px-6">
                  <Link
                    to={`/players/${encodeURIComponent(mate.playerId)}`}
                    className="hover:text-ember-light min-w-0 flex-1 truncate transition"
                  >
                    {mate.nickname ?? '알 수 없음'}
                  </Link>
                  <span className="text-fog shrink-0 text-xs">{mate.games}게임</span>
                </li>
              ))}
            </ul>
          ) : (
            <EmptyState title="함께한 팀원이 없습니다." />
          )}
        </Panel>
      </div>

      <Panel title="받은 칭호" className="mt-6">
        {profile.titles.length ? (
          <ul className="divide-y divide-white/5">
            {profile.titles.map((title) => (
              <li key={title.kind} className="flex items-center px-4 py-3 text-sm sm:px-6">
                <span className="min-w-0 flex-1 truncate">{titleLabel(title.kind)}</span>
                <span className="text-fog shrink-0 text-xs">{title.count}회</span>
              </li>
            ))}
          </ul>
        ) : (
          <EmptyState title="받은 칭호가 없습니다." />
        )}
      </Panel>

      <Panel title="최근 게임" className="mt-6">
        {profile.recentGames.length ? (
          <ul className="divide-y divide-white/5">
            {profile.recentGames.map(({ game, stage, outcome }) => (
              <li key={game.gameId}>
                <Link
                  to={`/matches/${encodeURIComponent(game.gameId)}`}
                  className="group flex items-start gap-4 px-4 py-3 sm:items-center sm:gap-5 sm:px-6"
                >
                  <span className="text-ember-light w-20 shrink-0 text-xs font-semibold whitespace-nowrap sm:w-24">
                    {stageReached(game.stage)}
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="group-hover:text-ember-light block truncate text-sm transition">
                      {game.hostNickname}의 게임
                      <span className="text-fog">
                        {' '}
                        · {game.players}인
                        {game.version !== null && ` · ${formatVersion(game.version)}`}
                      </span>
                    </span>
                    {/* 모바일은 결과·날짜를 제목 아래 줄로 내린다. */}
                    <span className="mt-1 block text-xs sm:hidden">
                      <span className={`font-semibold ${outcomeColors[outcome]}`}>
                        {stage !== null && `${stage}단계 `}
                        {outcomeLabels[outcome]}
                      </span>
                      <span className="text-fog whitespace-nowrap tabular-nums">
                        {' '}
                        · {formatDateTime(game.playedAt)}
                      </span>
                    </span>
                  </span>
                  <span
                    className={`hidden shrink-0 text-xs font-semibold sm:block ${outcomeColors[outcome]}`}
                  >
                    {stage !== null && `${stage}단계 `}
                    {outcomeLabels[outcome]}
                  </span>
                  <span className="text-fog hidden shrink-0 text-xs tabular-nums sm:block">
                    {formatDateTime(game.playedAt)}
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        ) : (
          <EmptyState title="최근 게임 기록이 없습니다." />
        )}
      </Panel>
    </>
  );
}

function Panel({
  title,
  className = '',
  children,
}: {
  title: string;
  className?: string;
  children: ReactNode;
}) {
  return (
    <section className={`border-line bg-surface overflow-hidden rounded-lg border ${className}`}>
      <h3 className="border-b border-white/10 px-4 py-3 font-semibold sm:px-6">{title}</h3>
      {children}
    </section>
  );
}

// 개인 기록은 1.0.8부터 쌓인다. 값을 보낸 판이 하나도 없으면 대시.
function totalText(value: number | null | undefined, format: (value: number) => string) {
  return value === null || value === undefined ? '-' : format(value);
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-xs">{label}</dt>
      <dd className="text-bone/90 mt-1 whitespace-pre-line">{value}</dd>
    </div>
  );
}
