import { Link, useSearchParams } from 'react-router-dom';
import { Page } from '../components/ui/Page';
import { EmptyState } from '../components/ui/EmptyState';
import { Pagination } from '../components/ui/Pagination';
import { buttonClass } from '../components/ui/buttonClass';
import { Icon } from '../components/Icon';
import { useApi } from '../hooks/useApi';
import { useAuth } from '../lib/authContext';
import { boardApi, firstInlineImage, formatDate, imageSrc, pageIndex } from '../lib/site';
import type { PostSummary } from '../lib/site';

export function Board() {
  const [params] = useSearchParams();
  const page = pageIndex(params);
  const { user } = useAuth();
  // 좋아요 표시(liked)는 보는 사람마다 달라 로그인·로그아웃하면 다시 불러온다.
  const state = useApi(() => boardApi.posts(page), [page, user?.id]);

  return (
    <Page title="자유게시판" lead="플레이어끼리 자유롭게 이야기를 나누세요.">
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        <div className="flex items-center justify-between border-b border-white/10 pb-3">
          <p className="text-fog text-xs">
            {state.status === 'ready' ? `총 ${state.data.totalElements}건` : ''}
          </p>
          {/* 비로그인이면 글쓰기 페이지가 로그인으로 보낸다. */}
          <Link to="/board/write" className={buttonClass('primary', 'px-4 py-2 text-sm')}>
            {/* "기"의 오른쪽 여백이 글꼴상 넓어 글자가 왼쪽으로 1px 치우쳐 보인다. */}
            <span className="relative left-px">글쓰기</span>
          </Link>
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
                      <span className="min-w-0 flex-1">
                        <span className="group-hover:text-ember-light block truncate text-sm transition">
                          {thumbnail(post) && (
                            <span className="text-fog mr-1.5 text-xs" aria-label="사진 있음">
                              [사진]
                            </span>
                          )}
                          {post.title}
                          {post.commentCount > 0 && (
                            <span className="text-ember-light ml-2 text-xs">
                              [{post.commentCount}]
                            </span>
                          )}
                        </span>
                        {/* 모바일은 작성자·날짜 칸이 제목 자리를 다 먹어서 제목 아래 줄로 내린다. */}
                        <span className="text-fog mt-1 flex min-w-0 items-center gap-2 text-xs sm:hidden">
                          <span className="truncate">{post.authorNickname}</span>
                          <time dateTime={post.createdAt} className="shrink-0">
                            {formatDate(post.createdAt)}
                          </time>
                          {post.likeCount > 0 && <Likes post={post} />}
                        </span>
                      </span>
                      {post.likeCount > 0 && (
                        <span className="hidden sm:contents">
                          <Likes post={post} />
                        </span>
                      )}
                      {thumbnail(post) && (
                        <img
                          src={imageSrc(thumbnail(post) ?? '')}
                          alt=""
                          loading="lazy"
                          className="size-11 shrink-0 rounded border border-white/10 object-cover"
                        />
                      )}
                      <span className="text-fog hidden w-24 shrink-0 truncate text-right text-xs sm:block">
                        {post.authorNickname}
                      </span>
                      <time
                        dateTime={post.createdAt}
                        className="text-fog hidden shrink-0 text-xs sm:block"
                      >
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

// 목록 썸네일: 대표 이미지가 없으면 본문의 첫 이미지.
function thumbnail(post: PostSummary) {
  return post.imageUrl ?? firstInlineImage(post.content);
}

function Likes({ post }: { post: PostSummary }) {
  return (
    <span
      className={`inline-flex shrink-0 items-center gap-1 text-xs ${post.liked ? 'text-ember-light' : 'text-fog'}`}
      aria-label={`좋아요 ${post.likeCount}`}
    >
      <Icon name="heart" className={`size-3.5 ${post.liked ? 'fill-current' : ''}`} />
      {post.likeCount}
    </span>
  );
}
