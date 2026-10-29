import { site } from '../content';

export function Hero() {
  return (
    <section id="top" className="relative overflow-hidden">
      <div className="grid-fog absolute inset-0" aria-hidden="true" />
      <div
        className="from-ember/35 absolute inset-x-0 top-0 h-[32rem] bg-gradient-to-b to-transparent"
        aria-hidden="true"
      />

      <div className="relative mx-auto max-w-6xl px-4 pt-20 pb-16 sm:px-6 sm:pt-28 sm:pb-24 lg:pt-36">
        <p className="text-ember-light text-xs font-semibold tracking-[0.3em] uppercase sm:text-sm">
          1~4인 협동 공포 탈출
        </p>
        <h1 className="mt-4 max-w-3xl text-4xl leading-tight font-bold tracking-tight sm:text-6xl lg:text-7xl">
          {site.name}
        </h1>
        <p className="text-fog mt-6 max-w-2xl text-lg leading-relaxed sm:text-xl">{site.tagline}</p>

        <div className="mt-10 flex flex-col gap-3 sm:flex-row">
          <a
            href="#download"
            className="bg-ember hover:bg-ember-light rounded px-6 py-3 text-center font-semibold transition"
          >
            다운로드
          </a>
          <a
            href="#features"
            className="border-line hover:border-fog rounded border px-6 py-3 text-center font-semibold transition"
          >
            게임 알아보기
          </a>
        </div>

        <dl className="border-line/60 mt-16 grid grid-cols-1 gap-6 border-t pt-8 sm:grid-cols-3">
          {site.facts.map((fact) => (
            <div key={fact.label}>
              <dt className="text-fog text-xs tracking-widest uppercase">{fact.label}</dt>
              <dd className="mt-1 text-lg font-semibold">{fact.value}</dd>
            </div>
          ))}
        </dl>
      </div>
    </section>
  );
}
