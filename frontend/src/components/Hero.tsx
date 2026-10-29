import { Link } from 'react-router-dom';
import { site } from '../content';
import { LaunchPanel } from './LaunchPanel';
import { Eyebrow } from './ui/Section';

// 키 비주얼: 실제 게임 안에서 촬영한 전화부스(public/media/hero-keyart.webp).
// 소개는 왼쪽, 게임 시작과 계정 패널은 오른쪽에 둔다.
export function Hero() {
  return (
    <section id="top" className="relative flex min-h-[500px] items-center overflow-hidden">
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

      <div className="relative mx-auto grid w-full max-w-7xl gap-10 px-4 pt-36 pb-12 sm:px-6 lg:grid-cols-[1fr_auto] lg:items-center lg:gap-16">
        <div className="max-w-2xl">
          <Eyebrow>1~4인 협동 공포 탈출</Eyebrow>
          <h1 className="font-display mt-4 text-5xl leading-[0.95] tracking-tight sm:text-7xl">
            {site.name}
          </h1>
          <p className="text-bone/80 mt-6 max-w-xl text-base leading-relaxed sm:text-lg">
            {site.tagline}
          </p>
          <dl className="mt-7 flex flex-wrap gap-x-8 gap-y-4">
            {site.facts.map((fact) => (
              <div key={fact.label}>
                <dt className="text-fog text-[11px] tracking-[0.25em] uppercase">{fact.label}</dt>
                <dd className="mt-1 font-semibold">{fact.value}</dd>
              </div>
            ))}
          </dl>
          <Link
            to="/about"
            className="text-bone/80 hover:text-bone mt-6 inline-block border-b border-white/30 pb-1 text-sm"
          >
            게임 자세히 보기 →
          </Link>
        </div>
        <div className="border-white/15 lg:border-l lg:pl-12">
          <LaunchPanel />
        </div>
      </div>
    </section>
  );
}
