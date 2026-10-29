import { site } from '../content';
import { GameStartButton } from './GameStartButton';
import { ButtonLink } from './ui/Button';
import { Eyebrow } from './ui/Section';

// 키 비주얼: 괴물 시점의 공장 복도(실제 플레이 화면).
export function Hero() {
  return (
    <section id="top" className="relative flex min-h-svh items-end overflow-hidden">
      <img
        src="/media/hero-corridor.webp"
        alt=""
        className="absolute inset-0 size-full object-cover object-center"
        fetchPriority="high"
      />
      <div
        className="from-ink via-ink/70 to-ink/20 absolute inset-0 bg-gradient-to-t"
        aria-hidden="true"
      />
      <div
        className="from-ink/80 absolute inset-0 bg-gradient-to-r via-transparent to-transparent"
        aria-hidden="true"
      />

      <div className="relative mx-auto w-full max-w-7xl px-4 pt-40 pb-14 sm:px-6 sm:pb-20">
        <Eyebrow>1~4인 협동 공포 탈출</Eyebrow>
        <h1 className="font-display mt-4 max-w-4xl text-5xl leading-[0.95] tracking-tight sm:text-7xl lg:text-8xl">
          {site.name}
        </h1>
        <p className="text-bone/80 mt-6 max-w-xl text-base leading-relaxed sm:text-lg">
          {site.tagline}
        </p>

        <div className="mt-8 flex flex-col gap-3 sm:flex-row sm:items-start">
          <GameStartButton />
          <ButtonLink href="#download" variant="secondary">
            다운로드
          </ButtonLink>
        </div>

        <dl className="mt-12 flex flex-wrap gap-x-10 gap-y-4 border-t border-white/10 pt-6">
          {site.facts.map((fact) => (
            <div key={fact.label}>
              <dt className="text-fog text-[11px] tracking-[0.25em] uppercase">{fact.label}</dt>
              <dd className="mt-1 font-semibold">{fact.value}</dd>
            </div>
          ))}
        </dl>
      </div>
    </section>
  );
}
