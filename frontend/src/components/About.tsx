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
          <figcaption className="bg-ink/80 text-fog absolute bottom-4 left-4 rounded pt-[7px] pr-[13px] pb-1.5 pl-3 text-xs backdrop-blur">
            다른 층의 팀원과 통화할 수 있는 전화부스
          </figcaption>
        </figure>

        <div>
          <Eyebrow>게임 소개</Eyebrow>
          <h2 className="font-display mt-3 text-3xl tracking-tight sm:text-4xl lg:text-5xl">
            수리를 마치고
            <br />
            공장을 탈출하세요
          </h2>
          <p className="text-fog mt-6 leading-relaxed">{site.description}</p>
          <p className="text-fog mt-4 leading-relaxed">
            멀리 떨어진 팀원과는 전화부스로 대화할 수 있습니다. 수리에 필요한 정보를 전하거나 서로의
            상황을 확인할 수 있지만, 전화벨과 통화 소리를 듣고 괴물이 찾아올 수도 있습니다. 괴물과
            맞서 싸울 수는 없으니, 주변을 살피며 수리를 이어가야 합니다.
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
