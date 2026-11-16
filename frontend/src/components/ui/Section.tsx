import type { ReactNode } from 'react';

// 모든 구역이 같은 폭·여백·제목 체계를 쓰도록 묶는다. 새 구역은 이 컴포넌트로 시작한다.
export function Section({
  id,
  eyebrow,
  title,
  lead,
  className = '',
  children,
}: {
  id: string;
  eyebrow?: string;
  title?: ReactNode;
  lead?: ReactNode;
  className?: string;
  children: ReactNode;
}) {
  return (
    // Page 제목(header) 바로 다음 구역은 제목 아래 여백·구분선이 이미 있어 위쪽 선·여백을 뺀다.
    <section
      id={id}
      className={`relative isolate border-t border-white/5 [header+&]:border-t-0 ${className}`}
    >
      <div className="relative mx-auto max-w-7xl px-4 py-20 sm:px-6 sm:py-28 [header+section>&]:pt-0">
        {(eyebrow || title) && (
          <header className="max-w-3xl">
            {eyebrow && <Eyebrow>{eyebrow}</Eyebrow>}
            {title && (
              <h2 className="font-display mt-3 text-3xl tracking-tight sm:text-4xl lg:text-5xl">
                {title}
              </h2>
            )}
            {lead && <p className="text-fog mt-5 leading-relaxed">{lead}</p>}
          </header>
        )}
        {children}
      </div>
    </section>
  );
}

export function Eyebrow({ children }: { children: ReactNode }) {
  return (
    <p className="text-ember-light text-xs font-semibold tracking-[0.3em] uppercase">{children}</p>
  );
}
