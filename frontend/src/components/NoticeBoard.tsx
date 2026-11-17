import { Link, useSearchParams } from 'react-router-dom';
import { useApi } from '../hooks/useApi';
import { noticeTypes, pageIndex, siteApi } from '../lib/site';
import { NoticeList } from './NoticeList';
import { EmptyState } from './ui/EmptyState';
import { Pagination } from './ui/Pagination';

export function NoticeBoard() {
  const [params] = useSearchParams();
  const type = noticeTypes.find((item) => item.value === params.get('type'))?.value;
  const page = pageIndex(params);
  const state = useApi(() => siteApi.notices(page, type), [page, type]);
  const tabs = [{ value: undefined, label: '전체' }, ...noticeTypes];

  return (
    <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
      <nav aria-label="공지 분류" className="flex border-b border-white/10">
        {tabs.map((tab) => (
          <Link
            key={tab.value ?? 'all'}
            to={tab.value ? `?type=${tab.value}` : '/notices'}
            aria-current={type === tab.value ? 'page' : undefined}
            className={`-mb-px border-b-2 px-3 py-3 text-sm sm:px-5 ${type === tab.value ? 'border-ember text-bone font-semibold' : 'text-fog hover:text-bone border-transparent'}`}
          >
            {tab.label}
          </Link>
        ))}
      </nav>
      <div className="min-h-64" aria-live="polite">
        {state.status === 'loading' && (
          <p className="text-fog py-12 text-center text-sm">불러오는 중…</p>
        )}
        {state.status === 'error' && (
          <EmptyState title="공지를 불러오지 못했습니다." detail={state.error.message} />
        )}
        {state.status === 'ready' &&
          (state.data.items.length ? (
            <>
              <p className="text-fog pt-6 pb-2 text-xs">총 {state.data.totalElements}건</p>
              <NoticeList items={state.data.items} />
            </>
          ) : (
            <EmptyState
              title={page > 0 ? '해당 페이지에 공지가 없습니다.' : '아직 등록된 공지가 없습니다.'}
            />
          ))}
      </div>
      {state.status === 'ready' && <Pagination page={page} totalPages={state.data.totalPages} />}
    </div>
  );
}
