import { useEffect, type ReactNode } from 'react';

// 이미지 확대 보기. 배경 클릭·ESC로 닫고, onPrev/onNext가 있으면 좌우 화살표 키로 넘긴다.
export function Lightbox({
  src,
  alt,
  caption,
  onClose,
  onPrev,
  onNext,
}: {
  src: string;
  alt: string;
  caption?: ReactNode;
  onClose: () => void;
  onPrev?: () => void;
  onNext?: () => void;
}) {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onClose();
      if (event.key === 'ArrowRight') onNext?.();
      if (event.key === 'ArrowLeft') onPrev?.();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose, onNext, onPrev]);

  return (
    <div
      className="bg-ink/95 fixed inset-0 z-40 flex items-center justify-center p-4"
      role="dialog"
      aria-modal="true"
      aria-label={alt}
      onClick={onClose}
    >
      <figure className="w-full max-w-6xl" onClick={(event) => event.stopPropagation()}>
        <img
          src={src}
          alt={alt}
          className="mx-auto max-h-[78svh] w-auto max-w-full rounded border border-white/10 object-contain"
        />
        {caption && <figcaption className="mt-3 text-sm">{caption}</figcaption>}
      </figure>
      {onPrev && (
        <button
          type="button"
          aria-label="이전 이미지"
          onClick={(event) => {
            event.stopPropagation();
            onPrev();
          }}
          className="absolute top-1/2 left-2 -translate-y-1/2 rounded-full border border-white/20 px-3 py-2 text-lg hover:border-white/60 sm:left-4"
        >
          ‹
        </button>
      )}
      {onNext && (
        <button
          type="button"
          aria-label="다음 이미지"
          onClick={(event) => {
            event.stopPropagation();
            onNext();
          }}
          className="absolute top-1/2 right-2 -translate-y-1/2 rounded-full border border-white/20 px-3 py-2 text-lg hover:border-white/60 sm:right-4"
        >
          ›
        </button>
      )}
      <button
        type="button"
        className="absolute top-4 right-4 rounded border border-white/20 px-3 py-1.5 text-sm hover:border-white/60"
        onClick={onClose}
      >
        닫기
      </button>
    </div>
  );
}
