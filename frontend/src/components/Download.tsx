import { useEffect, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { requirements } from '../content';
import { useRelease } from '../hooks/useRelease';
import { Button, ButtonLink } from './ui/Button';
import { Section } from './ui/Section';

export function Download() {
  const state = useRelease();
  // 게임 시작을 눌렀는데 실행되지 않아 넘어온 경우(useGameLaunch). 안내는 한 번만 보이게 기억해 두고
  // 주소의 state는 지운다(새로고침해도 다시 뜨지 않게).
  const { pathname, state: routeState } = useLocation();
  const navigate = useNavigate();
  const fromLaunch = !!(routeState as { launchFailed?: boolean } | null)?.launchFailed;
  const [launchFailed] = useState(fromLaunch);
  useEffect(() => {
    if (fromLaunch) navigate(pathname, { replace: true, state: null });
  }, [fromLaunch, navigate, pathname]);
  const release = state.status === 'ready' ? state.data : null;
  const unavailable = state.status === 'error';
  const downloadStatus =
    state.status === 'loading' ? '확인 중' : unavailable ? '일시 오류' : '준비 중';
  return (
    <Section id="download">
      <div className="border-ember/40 from-ember/25 via-surface to-surface relative overflow-hidden rounded-xl border bg-gradient-to-br p-6 sm:p-12">
        <div className="grid grid-cols-1 gap-10 lg:grid-cols-5">
          <div className="lg:col-span-3">
            {launchFailed && (
              <p
                role="status"
                className="border-ember/50 bg-ember/15 text-bone mb-6 rounded border px-4 py-3 text-sm"
              >
                게임이 실행되지 않았습니다. 아직 설치하지 않았다면 아래에서 설치 파일을 받아 주세요.
              </p>
            )}
            <h2 className="font-display text-3xl tracking-tight sm:text-4xl lg:text-5xl">
              공장에 들어갈 준비
            </h2>
            {unavailable ? (
              <p className="text-ember-light mt-5 max-w-lg leading-relaxed" role="alert">
                설치 파일 정보를 확인하지 못했습니다. 잠시 뒤 새로고침해 주세요.
              </p>
            ) : (
              <p className="text-fog mt-5 max-w-lg leading-relaxed">
                설치 파일을 받아 실행하면 설치가 끝나는 대로 게임이 켜집니다. 다음부터는 사이트의
                GAME START 버튼으로 바로 실행되고, 새 버전은 게임이 알아서 받습니다.
              </p>
            )}
            <div className="mt-8 flex flex-col gap-3 sm:flex-row sm:items-center">
              {release ? (
                <ButtonLink href={release.downloadUrl} download>
                  Windows용 다운로드 · {release.version}
                </ButtonLink>
              ) : (
                <Button disabled>Windows용 다운로드 · {downloadStatus}</Button>
              )}
              <span className="text-fog text-sm">
                무료 · 한국어 · 1~4인
                {release?.sizeBytes && ` · ${Math.round(release.sizeBytes / 1024 / 1024)} MB`}
              </span>
            </div>
          </div>

          <dl className="grid grid-cols-1 gap-4 border-t border-white/10 pt-8 sm:grid-cols-2 lg:col-span-2 lg:grid-cols-1 lg:border-t-0 lg:border-l lg:pt-0 lg:pl-10">
            {requirements.map((item) => (
              <div key={item.label}>
                <dt className="text-fog text-[11px] tracking-[0.25em] uppercase">{item.label}</dt>
                <dd className="mt-1 text-sm">{item.value}</dd>
              </div>
            ))}
          </dl>
        </div>
      </div>
    </Section>
  );
}
