import { useEffect, useState } from 'react';
import { media } from '../content';
import { Section } from './ui/Section';

export function Media() {
  const [selected, setSelected] = useState<number | null>(null);

  useEffect(() => {
    if (selected === null) {
      return;
    }
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setSelected(null);
      }
      if (event.key === 'ArrowRight') {
        setSelected((index) => (index === null ? null : (index + 1) % media.length));
      }
      if (event.key === 'ArrowLeft') {
        setSelected((index) => (index === null ? null : (index - 1 + media.length) % media.length));
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [selected]);

  return (
    <Section
      id="media"
      eyebrow="미디어"
      title="스크린샷"
      lead="개발 중인 플레이 화면입니다. 클릭하면 크게 볼 수 있습니다."
      className="bg-surface/50"
    >
      <ul className="mt-10 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {media.map((item, index) => (
          <li key={item.src} className={index === 0 ? 'sm:col-span-2 sm:row-span-2' : ''}>
            <button
              type="button"
              onClick={() => setSelected(index)}
              className="group bg-ink block size-full overflow-hidden rounded-lg border border-white/10"
            >
              <img
                src={item.src}
                alt={item.alt}
                loading="lazy"
                className="aspect-video size-full object-cover transition duration-500 group-hover:scale-105"
              />
            </button>
          </li>
        ))}
      </ul>

      {selected !== null && (
        <div
          className="bg-ink/95 fixed inset-0 z-40 flex items-center justify-center p-4"
          role="dialog"
          aria-modal="true"
          aria-label={media[selected].alt}
          onClick={() => setSelected(null)}
        >
          <figure className="max-w-6xl" onClick={(event) => event.stopPropagation()}>
            <img
              src={media[selected].src}
              alt={media[selected].alt}
              className="max-h-[80svh] w-auto rounded border border-white/10"
            />
            <figcaption className="text-fog mt-3 flex items-center justify-between text-sm">
              <span>{media[selected].alt}</span>
              <span>
                {selected + 1} / {media.length}
              </span>
            </figcaption>
          </figure>
          <button
            type="button"
            className="absolute top-4 right-4 rounded border border-white/20 px-3 py-1.5 text-sm hover:border-white/60"
            onClick={() => setSelected(null)}
          >
            닫기
          </button>
        </div>
      )}
    </Section>
  );
}
