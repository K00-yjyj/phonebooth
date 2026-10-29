import { Link, useSearchParams } from 'react-router-dom';
import { Page } from '../components/ui/Page';
import { EmptyState } from '../components/ui/EmptyState';
import { Pagination } from '../components/ui/Pagination';
import { buttonClass } from '../components/ui/buttonClass';
import { useApi } from '../hooks/useApi';
import { useAuth } from '../lib/authContext';
import { boardApi, formatDate, pageIndex } from '../lib/site';

export function Board() {
  const { user } = useAuth();
  const [params] = useSearchParams();
  const page = pageIndex(params);
  const state = useApi(() => boardApi.posts(page), [page]);

  return (
    <Page title="자유게시판" lead="플레이어끼리 자유롭게 이야기를 나누세요.">
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        <div className="flex items-center justify-between border-b border-white/10 pb-3">
          <p className="text-fog text-xs">
            {state.status === 'ready' ? `총 ${state.data.totalElements}건` : ''}
          </p>
          {user ? (
            <Link to="/board/write" className={buttonClass('primary', 'px-4 py-2 text-sm')}>
              글쓰기
            </Link>
          ) : (
            <Link to="/login" className="text-fog hover:text-bone text-sm">
              로그인하고 글쓰기
            </Link>
          )}
        </div>
        <div className="min-h-64" aria-live="polite">
          {state.status === 'loading' && (
            <p className="text-fog py-12 text-center text-sm">불러오는 중…</p>
          )}
          {state.status === 'error' && (
            <EmptyState title="글을 불러오지 못했습니다." detail={state.error.message} />
          )}
          {state.status === 'ready' &&
            (state.data.items.length ? (
              <ul className="divide-y divide-white/5">
                {state.data.items.map((post) => (
                  <li key={post.id}>
                    <Link
                      to={`/board/${post.id}`}
                      className="group flex items-center gap-3 py-4 sm:gap-5"
                    >
                      <span className="group-hover:text-ember-light min-w-0 flex-1 truncate text-sm transition">
                        {post.title}
                        {post.commentCount > 0 && (
                          <span className="text-ember-light ml-2 text-xs">
                            [{post.commentCount}]
                          </span>
                        )}
                      </span>
                      <span className="text-fog w-24 shrink-0 truncate text-right text-xs">
                        {post.authorNickname}
                      </span>
                      <time dateTime={post.createdAt} className="text-fog shrink-0 text-xs">
                        {formatDate(post.createdAt)}
                      </time>
                    </Link>
                  </li>
                ))}
              </ul>
            ) : (
              <EmptyState
                title={page > 0 ? '해당 페이지에 글이 없습니다.' : '아직 등록된 글이 없습니다.'}
              />
            ))}
        </div>
        {state.status === 'ready' && <Pagination page={page} totalPages={state.data.totalPages} />}
      </div>
    </Page>
  );
}
