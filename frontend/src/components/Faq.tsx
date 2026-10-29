import { faq } from '../content';
import { Section } from './ui/Section';

export function Faq() {
  return (
    <Section id="faq" eyebrow="FAQ" title="자주 묻는 질문" className="bg-surface/50">
      <div className="mt-10 grid grid-cols-1 gap-3 lg:grid-cols-2">
        {faq.map((item) => (
          <details
            key={item.q}
            className="group border-line bg-ink/60 open:border-ember/60 rounded-lg border"
          >
            <summary className="flex cursor-pointer items-center justify-between gap-4 px-5 py-4 font-semibold select-none">
              {item.q}
              <span
                className="text-fog group-open:text-ember-light transition group-open:rotate-45"
                aria-hidden="true"
              >
                +
              </span>
            </summary>
            <p className="text-fog px-5 pb-5 text-sm leading-relaxed">{item.a}</p>
          </details>
        ))}
      </div>
    </Section>
  );
}
