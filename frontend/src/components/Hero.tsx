import { site } from '../content';
import { LaunchPanel } from './LaunchPanel';
import { Eyebrow } from './ui/Section';

// 키 비주얼: 실제 게임 안에서 촬영한 전화부스(public/media/hero-keyart.webp).
// 부스가 오른쪽에 있어 왼쪽에 제목과 게임 시작 패널을 둔다.
export function Hero() {
  return (
    <section
      id="top"
      className="relative flex min-h-[88svh] items-end overflow-hidden lg:min-h-svh"
    >
      <img
        src="/media/hero-keyart.webp"
        alt=""
        className="absolute inset-0 size-full object-cover object-[72%_center] lg:object-center"
        fetchPriority="high"
      />
      <div
        className="from-ink via-ink/50 absolute inset-0 bg-gradient-to-t to-transparent"
        aria-hidden="true"
      />
      <div
        className="from-ink/90 via-ink/40 absolute inset-0 bg-gradient-to-r to-transparent"
        aria-hidden="true"
      />

      <div className="relative mx-auto w-full max-w-7xl px-4 pt-36 pb-12 sm:px-6 sm:pb-16">
        <div className="max-w-2xl">
          <Eyebrow>1~4인 협동 공포 탈출</Eyebrow>
          <h1 className="font-display mt-4 text-5xl leading-[0.95] tracking-tight sm:text-7xl lg:text-8xl">
            {site.name}
          </h1>
          <p className="text-bone/80 mt-6 max-w-xl text-base leading-relaxed sm:text-lg">
            {site.tagline}
          </p>
        </div>

        <div className="mt-10 flex flex-col gap-10 border-t border-white/10 pt-8 sm:flex-row sm:items-center">
          <LaunchPanel layout="row" />
          <dl className="flex flex-wrap gap-x-10 gap-y-4 sm:ml-auto">
            {site.facts.map((fact) => (
              <div key={fact.label}>
                <dt className="text-fog text-[11px] tracking-[0.25em] uppercase">{fact.label}</dt>
                <dd className="mt-1 font-semibold">{fact.value}</dd>
              </div>
            ))}
          </dl>
        </div>
      </div>
    </section>
  );
}
