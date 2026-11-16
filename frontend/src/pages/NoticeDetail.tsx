import { useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { Page } from '../components/ui/Page';
import { EmptyState } from '../components/ui/EmptyState';
import { buttonClass } from '../components/ui/buttonClass';
import { useApi } from '../hooks/useApi';
import { useAuth } from '../lib/authContext';
import { formatDate, noticeLabel, siteApi } from '../lib/site';

export function NoticeDetail() {
  const { id = '' } = useParams();
  const state = useApi(() => siteApi.notice(id), [id]);
  const { user } = useAuth();
  const navigate = useNavigate();
  const [error, setError] = useState<string | null>(null);

  const remove = async () => {
    if (!window.confirm('이 공지를 삭제할까요?')) return;
    try {
      await siteApi.deleteNotice(id);
      navigate('/notices');
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : '삭제하지 못했습니다.');
    }
  };
  return (
    <Page title="공지사항">
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        {state.status === 'loading' && <p className="text-fog py-12">불러오는 중…</p>}
        {state.status === 'error' && (
          <EmptyState
            title={
              state.error.status === 404
                ? '소식을 찾을 수 없습니다.'
                : '소식을 불러오지 못했습니다.'
            }
            detail={
              state.error.status === 404
                ? '삭제되었거나 공개되지 않은 글입니다.'
                : state.error.message
            }
          />
        )}
        {state.status === 'ready' && (
          <article>
            <header className="border-y border-white/10 py-7">
              <div className="text-fog flex gap-4 text-xs">
                <span className="text-ember-light">{noticeLabel(state.data.type)}</span>
                <time dateTime={state.data.publishedAt}>{formatDate(state.data.publishedAt)}</time>
                {user?.admin && (
                  <>
                    <Link to={`/notices/${id}/edit`} className="hover:text-bone">
                      수정
                    </Link>
                    <button type="button" onClick={remove} className="hover:text-bone">
                      삭제
                    </button>
                  </>
                )}
              </div>
              <h2 className="mt-4 text-2xl font-semibold break-words sm:text-3xl">
                {state.data.title}
              </h2>
            </header>
            <div className="text-bone/85 min-h-64 py-10 leading-loose break-words whitespace-pre-wrap">
              {state.data.content}
            </div>
          </article>
        )}
        {error && (
          <p role="alert" className="text-ember-light mt-4 text-sm">
            {error}
          </p>
        )}
        {/* 글을 못 찾으면 안내가 가운데라 돌아가기 버튼도 가운데에 둔다. */}
        <div
          className={`mt-6 border-t border-white/10 pt-6 ${state.status === 'error' ? 'flex justify-center' : ''}`}
        >
          <Link to="/notices" className={buttonClass('secondary')}>
            목록으로
          </Link>
        </div>
      </div>
    </Page>
  );
}
