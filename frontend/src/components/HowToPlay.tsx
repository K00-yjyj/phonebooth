import { steps } from '../content';
import { Section } from './ui/Section';

export function HowToPlay() {
  return (
    <Section
      id="how-to-play"
      eyebrow="플레이"
      title="한 판은 이렇게 흘러갑니다"
      className="overflow-hidden"
    >
      <img
        src="/media/flashlight-door.webp"
        alt=""
        loading="lazy"
        className="absolute inset-0 -z-10 size-full object-cover opacity-20"
      />
      <div
        className="from-ink via-ink/80 to-ink absolute inset-0 -z-10 bg-gradient-to-b"
        aria-hidden="true"
      />

      <ol className="mt-12 grid grid-cols-1 gap-6 md:grid-cols-3">
        {steps.map((step, index) => (
          <li
            key={step.title}
            className="bg-ink/70 rounded-lg border border-white/10 p-6 backdrop-blur-sm"
          >
            <span className="font-display text-ember-light/80 text-4xl" aria-hidden="true">
              {String(index + 1).padStart(2, '0')}
            </span>
            <h3 className="mt-3 text-lg font-semibold">{step.title}</h3>
            <p className="text-fog mt-2 text-sm leading-relaxed">{step.body}</p>
          </li>
        ))}
      </ol>
    </Section>
  );
}
