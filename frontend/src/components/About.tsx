import { pillars, site } from '../content';
import { Icon } from './Icon';
import { Eyebrow, Section } from './ui/Section';

export function About() {
  return (
    <Section id="about">
      <div className="grid grid-cols-1 items-center gap-12 lg:grid-cols-2">
        <figure className="relative">
          <img
            src="/media/booth.webp"
            alt="어둠 속에 불 켜진 전화부스"
            loading="lazy"
            className="w-full rounded-lg border border-white/10 object-cover shadow-2xl shadow-black/60"
          />
          <figcaption className="bg-ink/80 text-fog absolute bottom-4 left-4 rounded px-3 py-1.5 text-xs backdrop-blur">
            멀리 있는 팀원과 말할 유일한 방법, 전화부스
          </figcaption>
        </figure>

        <div>
          <Eyebrow>게임 소개</Eyebrow>
          <h2 className="font-display mt-3 text-3xl tracking-tight sm:text-4xl lg:text-5xl">
            흩어져야 살고,
            <br />
            모여야 들킨다
          </h2>
          <p className="text-fog mt-6 leading-relaxed">{site.description}</p>
          <p className="text-fog mt-4 leading-relaxed">
            전투도, 시간 제한도, 미니맵도 없습니다. 괴물은 쫓아내는 것이 아니라 피하는 것이고, 누가
            살아 있는지는 전화기 너머 목소리로만 알 수 있습니다.
          </p>
        </div>
      </div>

      <ul className="mt-16 grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {pillars.map((pillar) => (
          <li
            key={pillar.title}
            className="border-line bg-surface hover:border-ember/70 rounded-lg border p-6 transition"
          >
            <span className="bg-ember/15 text-ember-light inline-flex rounded-md p-2">
              <Icon name={pillar.icon} />
            </span>
            <h3 className="mt-4 text-lg font-semibold">{pillar.title}</h3>
            <p className="text-fog mt-2 text-sm leading-relaxed">{pillar.body}</p>
          </li>
        ))}
      </ul>
    </Section>
  );
}
