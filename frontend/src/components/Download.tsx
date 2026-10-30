import { requirements } from '../content';
import { useRelease } from '../hooks/useRelease';
import { Button, ButtonLink } from './ui/Button';
import { Eyebrow, Section } from './ui/Section';

export function Download() {
  const release = useRelease();
  return (
    <Section id="download">
      <div className="border-ember/40 from-ember/25 via-surface to-surface relative overflow-hidden rounded-xl border bg-gradient-to-br p-6 sm:p-12">
        <div className="grid grid-cols-1 gap-10 lg:grid-cols-5">
          <div className="lg:col-span-3">
            <Eyebrow>다운로드</Eyebrow>
            <h2 className="font-display mt-3 text-3xl tracking-tight sm:text-4xl lg:text-5xl">
              공장에 들어갈 준비
            </h2>
            <p className="text-fog mt-5 max-w-lg leading-relaxed">
              {release
                ? '설치 파일을 받아 실행하면 설치가 끝나는 대로 게임이 켜집니다. 다음부터는 사이트의 GAME START 버튼으로 바로 실행되고, 새 버전은 게임이 알아서 받습니다.'
                : '설치 파일을 받아 실행하면 바로 플레이할 수 있습니다. 지금은 테스트 빌드를 준비하고 있으며, 공개되는 즉시 이곳에서 받을 수 있습니다.'}
            </p>
            <div className="mt-8 flex flex-col gap-3 sm:flex-row sm:items-center">
              {release ? (
                <ButtonLink href={release.downloadUrl} download>
                  Windows용 다운로드 · {release.version}
                </ButtonLink>
              ) : (
                <Button disabled>Windows용 다운로드 · 준비 중</Button>
              )}
              <span className="text-fog text-sm">
                무료 · 한국어 · 1~4인
                {release && ` · ${Math.round(release.sizeBytes / 1024 / 1024)} MB`}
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
