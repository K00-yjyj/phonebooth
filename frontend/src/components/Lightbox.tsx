import { useLayoutEffect, useRef, type ReactNode } from 'react';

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
  const dialog = useRef<HTMLDialogElement>(null);
  const closeButton = useRef<HTMLButtonElement>(null);

  useLayoutEffect(() => {
    const element = dialog.current;
    if (!element) return;
    const opener = document.activeElement;
    element.showModal();
    closeButton.current?.focus();
    return () => {
      element.close();
      if (opener instanceof HTMLElement && opener.isConnected)
        opener.focus({ preventScroll: true });
    };
  }, []);

  return (
    <dialog
      ref={dialog}
      className="bg-ink/95 text-bone fixed inset-0 h-dvh max-h-none w-screen max-w-none items-center justify-center overscroll-contain p-4 open:flex"
      aria-label={alt}
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
      onClick={(event) => {
        if (event.target === event.currentTarget) onClose();
      }}
      onKeyDown={(event) => {
        if (event.key === 'ArrowRight') onNext?.();
        if (event.key === 'ArrowLeft') onPrev?.();
        if (event.key !== 'Tab') return;
        const controls =
          event.currentTarget.querySelectorAll<HTMLElement>('a[href], button:enabled');
        const first = controls[0];
        const last = controls[controls.length - 1];
        const atEdge = event.shiftKey ? event.target === first : event.target === last;
        if (atEdge) {
          event.preventDefault();
          (event.shiftKey ? last : first)?.focus();
        }
      }}
    >
      <figure className="w-full max-w-6xl">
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
          onClick={onPrev}
          className="absolute top-1/2 left-2 -translate-y-1/2 rounded-full border border-white/20 px-3 py-2 text-lg hover:border-white/60 sm:left-4"
        >
          ‹
        </button>
      )}
      {onNext && (
        <button
          type="button"
          aria-label="다음 이미지"
          onClick={onNext}
          className="absolute top-1/2 right-2 -translate-y-1/2 rounded-full border border-white/20 px-3 py-2 text-lg hover:border-white/60 sm:right-4"
        >
          ›
        </button>
      )}
      <button
        ref={closeButton}
        type="button"
        className="absolute top-4 right-4 rounded border border-white/20 px-3 py-1.5 text-sm hover:border-white/60"
        onClick={onClose}
      >
        닫기
      </button>
    </dialog>
  );
}
