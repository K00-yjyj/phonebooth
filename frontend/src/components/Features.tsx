import { pillars, site } from '../content';
import { Icon } from './Icon';

export function Features() {
  return (
    <section id="features" className="border-line/60 border-t">
      <div className="mx-auto max-w-6xl px-4 py-16 sm:px-6 sm:py-24">
        <div className="max-w-2xl">
          <p className="text-ember-light text-xs font-semibold tracking-[0.3em] uppercase">게임</p>
          <h2 className="mt-3 text-3xl font-bold tracking-tight sm:text-4xl">
            흩어져야 살고, 모여야 들킨다
          </h2>
          <p className="text-fog mt-4 leading-relaxed">{site.description}</p>
        </div>

        <ul className="mt-12 grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {pillars.map((pillar) => (
            <li
              key={pillar.title}
              className="bg-surface border-line hover:border-ember/70 rounded-lg border p-6 transition"
            >
              <span className="bg-ember/15 text-ember-light inline-flex rounded-md p-2">
                <Icon name={pillar.icon} />
              </span>
              <h3 className="mt-4 text-lg font-semibold">{pillar.title}</h3>
              <p className="text-fog mt-2 text-sm leading-relaxed">{pillar.body}</p>
            </li>
          ))}
        </ul>
      </div>
    </section>
  );
}
