import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { Hero } from '../components/Hero';
import { NoticeList } from '../components/NoticeList';
import { RankingTable } from '../components/RankingTable';
import { useApi } from '../hooks/useApi';
import { useRelease } from '../hooks/useRelease';
import { siteApi } from '../lib/site';

function Preview({ title, to, children }: { title: string; to: string; children: ReactNode }) {
  return (
    <section className="border-line bg-surface min-w-0 rounded-lg border p-5 sm:p-6">
      <header className="mb-3 flex items-center justify-between gap-4">
        <h2 className="text-lg font-bold">{title}</h2>
        <Link
          to={to}
          className="text-fog hover:text-bone text-xs"
          aria-label={`${title} 전체 보기`}
        >
          전체 보기 →
        </Link>
      </header>
      {children}
    </section>
  );
}

export function Home() {
  const state = useApi(siteApi.home);
  const release = useRelease();
  const downloadLabel =
    release.status === 'ready'
      ? release.data
        ? `설치 파일 받기 · ${release.data.version} →`
        : '테스트 빌드 준비 중 →'
      : '다운로드 정보 보기 →';
  const status =
    state.status === 'loading'
      ? '불러오는 중…'
      : '소식을 불러오지 못했습니다. 잠시 후 다시 확인해 주세요.';

  return (
    <main>
      <Hero />
      <div className="relative mx-auto max-w-7xl space-y-5 px-4 py-8 sm:px-6 sm:py-10">
        <div className="grid gap-5 lg:grid-cols-[1.4fr_1fr]">
          <Preview title="새 소식" to="/notices">
            {state.status === 'ready' ? (
              state.data.notices.length ? (
                <NoticeList items={state.data.notices} />
              ) : (
                <p className="text-fog flex min-h-44 items-center justify-center text-sm">
                  아직 등록된 소식이 없습니다.
                </p>
              )
            ) : (
              <p
                className="text-fog flex min-h-44 items-center justify-center text-sm"
                role="status"
              >
                {status}
              </p>
            )}
          </Preview>
          <Preview title="탈출 랭킹" to="/ranking">
            {state.status === 'ready' ? (
              state.data.rankings.length ? (
                <RankingTable items={state.data.rankings} compact />
              ) : (
                <p className="text-fog flex min-h-44 items-center justify-center text-sm">
                  아직 집계된 기록이 없습니다.
                </p>
              )
            ) : (
              <p
                className="text-fog flex min-h-44 items-center justify-center text-sm"
                role="status"
              >
                {state.status === 'loading' ? '불러오는 중…' : '랭킹을 불러오지 못했습니다.'}
              </p>
            )}
          </Preview>
        </div>

        <div className="grid gap-5 sm:grid-cols-2 lg:grid-cols-4">
          <Link
            to="/about"
            className="group border-line bg-surface relative isolate overflow-hidden rounded-lg border p-6 sm:col-span-2"
          >
            <img
              src="/media/booth.webp"
              alt=""
              loading="lazy"
              className="absolute inset-0 -z-20 size-full object-cover object-center opacity-35 transition duration-300 group-hover:scale-105"
            />
            <div
              className="from-ink/90 absolute inset-0 -z-10 bg-gradient-to-r to-transparent"
              aria-hidden="true"
            />
            <span className="text-ember-light text-xs font-semibold">게임소개</span>
            <h2 className="mt-4 text-xl font-bold">수리를 마치고 공장을 탈출하세요</h2>
            <p className="text-bone/70 mt-3 max-w-sm text-sm leading-relaxed">
              역할을 나누고, 전화로 정보를 주고받으며 괴물을 피해 살아남으세요.
            </p>
            <span className="mt-5 inline-block text-xs">자세히 보기 →</span>
          </Link>
          <Link
            to="/gallery"
            className="group border-line bg-surface relative isolate overflow-hidden rounded-lg border p-6"
          >
            <img
              src="/media/flashlight-door.webp"
              alt=""
              loading="lazy"
              className="absolute inset-0 -z-20 size-full object-cover opacity-30 transition duration-300 group-hover:scale-105"
            />
            <div
              className="from-ink/90 absolute inset-0 -z-10 bg-gradient-to-t to-transparent"
              aria-hidden="true"
            />
            <span className="text-ember-light text-xs font-semibold">갤러리</span>
            <h2 className="mt-4 text-xl font-bold">게임 속 공장 둘러보기</h2>
            <p className="text-bone/70 mt-3 text-sm">실제 플레이 스크린샷</p>
            <span className="mt-5 inline-block text-xs">스크린샷 보기 →</span>
          </Link>
          <div className="grid gap-5">
            <Link
              to="/guide"
              className="border-line bg-surface hover:border-ember rounded-lg border p-5 transition"
            >
              <h2 className="font-bold">처음 오셨나요?</h2>
              <p className="text-fog mt-2 text-sm">플레이 가이드·자주 묻는 질문 →</p>
            </Link>
            <Link
              to="/download"
              className="border-ember/50 bg-ember/10 hover:border-ember-light rounded-lg border p-5 transition"
            >
              <h2 className="font-bold">Windows 다운로드</h2>
              <p className="text-fog mt-2 text-sm">{downloadLabel}</p>
            </Link>
          </div>
        </div>
      </div>
    </main>
  );
}
