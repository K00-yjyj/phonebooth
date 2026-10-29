import { steps } from '../content';

export function HowToPlay() {
  return (
    <section id="how-to-play" className="border-line/60 bg-surface/50 border-t">
      <div className="mx-auto max-w-6xl px-4 py-16 sm:px-6 sm:py-24">
        <p className="text-ember-light text-xs font-semibold tracking-[0.3em] uppercase">플레이</p>
        <h2 className="mt-3 text-3xl font-bold tracking-tight sm:text-4xl">
          한 판은 이렇게 흘러갑니다
        </h2>

        <ol className="mt-12 grid grid-cols-1 gap-8 md:grid-cols-3">
          {steps.map((step, index) => (
            <li key={step.title} className="relative pl-14">
              <span
                className="border-ember text-ember-light absolute top-0 left-0 flex size-10 items-center justify-center rounded-full border font-semibold"
                aria-hidden="true"
              >
                {index + 1}
              </span>
              <h3 className="text-lg font-semibold">{step.title}</h3>
              <p className="text-fog mt-2 text-sm leading-relaxed">{step.body}</p>
            </li>
          ))}
        </ol>

        <p className="text-fog border-line/60 mt-12 border-l-2 pl-4 text-sm">
          전투도, 시간 제한도, 미니맵도 없습니다. 괴물은 쫓아내는 것이 아니라 피하는 것입니다.
        </p>
      </div>
    </section>
  );
}
