import { site } from '../content';
import { BoothVisual } from './BoothVisual';
import { LaunchPanel } from './LaunchPanel';
import { Eyebrow } from './ui/Section';

// 게임 표지와 같은 구성: 공장 배경(PhoneboothMenuBackdrop) 위에 붉은 전화부스, 그 아래 게임 시작 패널.
export function Hero() {
  return (
    <section id="top" className="relative flex min-h-svh items-end overflow-hidden">
      <img
        src="/media/title-backdrop.webp"
        alt=""
        className="absolute inset-0 size-full object-cover object-[70%_center]"
        fetchPriority="high"
      />
      <div
        className="from-ink via-ink/75 to-ink/40 absolute inset-0 bg-gradient-to-t"
        aria-hidden="true"
      />
      <div
        className="from-ink/90 via-ink/40 absolute inset-0 bg-gradient-to-r to-transparent"
        aria-hidden="true"
      />

      <div className="relative mx-auto grid w-full max-w-7xl grid-cols-1 items-end gap-10 px-4 pt-36 pb-14 sm:px-6 sm:pb-20 lg:grid-cols-[1.1fr_1fr] lg:gap-6">
        <div className="pb-6">
          <Eyebrow>1~4인 협동 공포 탈출</Eyebrow>
          <h1 className="font-display mt-4 max-w-4xl text-5xl leading-[0.95] tracking-tight sm:text-7xl lg:text-8xl">
            {site.name}
          </h1>
          <p className="text-bone/80 mt-6 max-w-xl text-base leading-relaxed sm:text-lg">
            {site.tagline}
          </p>

          <dl className="mt-10 flex flex-wrap gap-x-10 gap-y-4 border-t border-white/10 pt-6">
            {site.facts.map((fact) => (
              <div key={fact.label}>
                <dt className="text-fog text-[11px] tracking-[0.25em] uppercase">{fact.label}</dt>
                <dd className="mt-1 font-semibold">{fact.value}</dd>
              </div>
            ))}
          </dl>
        </div>

        <div className="relative mx-auto w-full max-w-md lg:max-w-lg">
          <BoothVisual className="-mb-16 sm:-mb-20" />
          <div className="relative flex justify-center">
            <LaunchPanel />
          </div>
        </div>
      </div>
    </section>
  );
}
