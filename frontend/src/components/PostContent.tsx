import { useState } from 'react';
import { Lightbox } from './Lightbox';
import { imageSrc, splitContent } from '../lib/site';

// 글 본문. 이미지 줄은 그 자리에 이미지로 보이고, 누르면 크게 본다.
export function PostContent({ content, title }: { content: string; title: string }) {
  const parts = splitContent(content);
  const [zoomed, setZoomed] = useState<string | null>(null);
  const [unavailable, setUnavailable] = useState<Set<string>>(() => new Set());

  return (
    <div className="text-bone/90 min-h-40 space-y-5 py-8 text-[15px] leading-8 break-words sm:text-base">
      {parts.map((part, index) => {
        if (part.kind === 'text') {
          return (
            <p key={index} className="whitespace-pre-wrap">
              {part.text}
            </p>
          );
        }
        if (unavailable.has(part.url)) {
          return (
            <p key={index} className="text-fog text-sm">
              이미지를 표시할 수 없습니다.
            </p>
          );
        }
        return (
          <button
            key={index}
            type="button"
            onClick={() => setZoomed(part.url)}
            className="block max-w-full cursor-zoom-in"
            aria-label="이미지 크게 보기"
          >
            <img
              src={imageSrc(part.url)}
              alt={`${title} 이미지`}
              loading="lazy"
              onError={() => setUnavailable((current) => new Set(current).add(part.url))}
              className="max-h-[70svh] max-w-full rounded border border-white/10 object-contain"
            />
          </button>
        );
      })}
      {zoomed && (
        <Lightbox src={imageSrc(zoomed)} alt={`${title} 이미지`} onClose={() => setZoomed(null)} />
      )}
    </div>
  );
}
