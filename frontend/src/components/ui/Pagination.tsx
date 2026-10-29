import { Link, useSearchParams } from 'react-router-dom';

export function Pagination({ page, totalPages }: { page: number; totalPages: number }) {
  const [params] = useSearchParams();
  const href = (index: number) => {
    const next = new URLSearchParams(params);
    next.set('page', String(index + 1));
    return `?${next}`;
  };
  const linkClass = 'rounded border border-white/15 px-4 py-2 text-sm hover:border-ember-light';
  if (totalPages === 0 && page === 0) return null;
  if (page >= totalPages) {
    return (
      <nav aria-label="페이지 이동" className="mt-8 text-center">
        <Link to={href(0)} className={linkClass}>
          첫 페이지로
        </Link>
      </nav>
    );
  }

  return (
    <nav aria-label="페이지 이동" className="mt-8 flex items-center justify-center gap-5">
      {page > 0 ? (
        <Link to={href(page - 1)} className={linkClass}>
          이전
        </Link>
      ) : (
        <span aria-disabled="true" className="text-fog/50 px-4 py-2 text-sm">
          이전
        </span>
      )}
      <span className="text-fog text-sm" aria-live="polite">
        {page + 1} / {Math.max(totalPages, 1)}
      </span>
      {page + 1 < totalPages ? (
        <Link to={href(page + 1)} className={linkClass}>
          다음
        </Link>
      ) : (
        <span aria-disabled="true" className="text-fog/50 px-4 py-2 text-sm">
          다음
        </span>
      )}
    </nav>
  );
}
