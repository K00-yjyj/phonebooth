import { useState, type FormEvent } from 'react';
import { Link, Navigate, useLocation, useNavigate, useParams } from 'react-router-dom';
import { Page } from '../components/ui/Page';
import { EmptyState } from '../components/ui/EmptyState';
import { Button } from '../components/ui/Button';
import { CharCount } from '../components/ui/CharCount';
import { buttonClass } from '../components/ui/buttonClass';
import { Icon } from '../components/Icon';
import { Lightbox } from '../components/Lightbox';
import { PostContent } from '../components/PostContent';
import { useApi } from '../hooks/useApi';
import { useAuth } from '../lib/authContext';
import type { AuthUser } from '../lib/authStorage';
import {
  boardApi,
  formatDateTime,
  galleryLabel,
  imageSrc,
  postBase,
  type Comment,
  type LikeStatus,
  type PostDetail,
} from '../lib/site';
import { useLoginReturn } from '../hooks/useLoginReturn';

const textButton = 'text-fog hover:text-bone text-xs transition';

// 글·댓글 좋아요 공통 동작. 누르자마자 숫자를 바꾸고(낙관적 갱신) 서버 응답으로 맞춘다.
// 실패하면 되돌린다. apply는 현재 값을 받아 새 값을 돌려주는 함수를 받는다.
async function toggleLike(
  wasLiked: boolean,
  apply: (change: (value: LikeStatus) => LikeStatus) => void,
  send: () => Promise<LikeStatus>,
  run: (action: () => Promise<unknown>) => Promise<boolean>,
) {
  const step = wasLiked ? -1 : 1;
  apply((value) => ({ liked: !wasLiked, likeCount: value.likeCount + step }));
  const ok = await run(async () => {
    const status = await send();
    apply(() => status);
  });
  if (!ok) {
    apply((value) => ({ liked: wasLiked, likeCount: value.likeCount - step }));
  }
}

// 서버에서 받은 글을 화면에서 바로 고쳐 쓰기 위한 복사본. 좋아요·댓글은 글을 다시 불러오지 않고
// 이 복사본만 바꾼다. 다른 글을 열어 source가 바뀌면 복사본을 버리고 새 글을 쓴다.
function useLocalCopy<T>(source: T) {
  const [copy, setCopy] = useState({ source, value: source });
  const value = copy.source === source ? copy.value : source;
  const update = (change: (value: T) => T) =>
    setCopy((previous) => {
      const base = previous.source === source ? previous.value : source;
      return { source, value: change(base) };
    });
  return [value, update] as const;
}

export function BoardPost() {
  const loginReturn = useLoginReturn();
  const { id = '' } = useParams();
  const { user } = useAuth();
  const navigate = useNavigate();
  const { pathname } = useLocation();
  const [error, setError] = useState<string | null>(null);
  // 좋아요 표시(liked)는 보는 사람마다 달라 로그인·로그아웃하면 다시 불러온다.
  const state = useApi(() => boardApi.post(id), [id, user?.id]);
  // 주소로 어느 게시판인지 정한다. 글을 받은 뒤 분류가 다르면 맞는 주소로 옮긴다(예전 /board 링크의 갤러리 글).
  const base = pathname.startsWith('/gallery') ? '/gallery' : '/board';
  const boardName = base === '/gallery' ? '갤러리' : '자유게시판';

  const run = async (action: () => Promise<unknown>) => {
    setError(null);
    try {
      await action();
      return true;
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : '요청에 실패했습니다.');
      return false;
    }
  };

  const removePost = async () => {
    if (window.confirm('이 글을 삭제할까요?') && (await run(() => boardApi.deletePost(id)))) {
      navigate(base);
    }
  };

  if (state.status === 'ready' && postBase(state.data.category) !== base) {
    return <Navigate to={`${postBase(state.data.category)}/${id}`} replace />;
  }

  return (
    <Page title={boardName}>
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        <div>
          {state.status === 'loading' && <p className="text-fog py-12">불러오는 중…</p>}
          {state.status === 'error' && (
            <EmptyState
              title={state.error.isMissing ? '글을 찾을 수 없습니다.' : '글을 불러오지 못했습니다.'}
              detail={state.error.isMissing ? '삭제된 글입니다.' : state.error.message}
            />
          )}
          {state.status === 'ready' && (
            <PostBody
              source={state.data}
              user={user}
              run={run}
              onRemove={removePost}
              onLoginNeeded={() => navigate('/login', { state: loginReturn })}
            />
          )}
          {error && (
            <p role="alert" className="text-ember-light mt-4 text-sm">
              {error}
            </p>
          )}
          {/* 글을 못 찾으면 안내가 가운데라 돌아가기 버튼도 가운데에 둔다. */}
          <div className={`mt-10 ${state.status === 'error' ? 'flex justify-center' : ''}`}>
            <Link to={base} className={buttonClass('secondary', 'px-5 py-2.5 text-sm')}>
              <span className="nudge-r">목록으로</span>
            </Link>
          </div>
        </div>
      </div>
    </Page>
  );
}

function PostBody({
  source,
  user,
  run,
  onRemove,
  onLoginNeeded,
}: {
  source: PostDetail;
  user: AuthUser | null;
  run: (action: () => Promise<unknown>) => Promise<boolean>;
  onRemove: () => void;
  onLoginNeeded: () => void;
}) {
  const loginReturn = useLoginReturn();
  const [post, update] = useLocalCopy(source);
  const [likePending, setLikePending] = useState(false);
  const [zoomed, setZoomed] = useState(false);
  const id = String(post.id);
  const mine = user?.id === post.authorId;

  const likePost = async () => {
    if (!user) {
      onLoginNeeded();
      return;
    }
    const wasLiked = post.liked;
    setLikePending(true);
    await toggleLike(
      wasLiked,
      (change) => update((value) => ({ ...value, ...change(value) })),
      () => (wasLiked ? boardApi.unlike(id) : boardApi.like(id)),
      run,
    );
    setLikePending(false);
  };

  const setComments = (change: (comments: Comment[]) => Comment[]) =>
    update((value) => ({ ...value, comments: change(value.comments) }));
  const updateComment = (commentId: number, change: (comment: Comment) => Comment) =>
    setComments((comments) =>
      comments.map((item) => (item.id === commentId ? change(item) : item)),
    );

  return (
    <>
      <article>
        <header className="border-b border-white/10 pb-6">
          {post.category !== 'free' && (
            <p className="text-ember-light mb-2 text-xs font-semibold">
              갤러리 · {galleryLabel(post.category)}
            </p>
          )}
          <h2 className="text-2xl font-semibold break-words sm:text-3xl">{post.title}</h2>
          {/* 왼쪽은 작성 정보, 오른쪽은 작성자 조작. 섞이지 않게 나눈다. */}
          <div className="mt-4 flex flex-wrap items-center gap-x-3 gap-y-2 text-xs">
            <span className="text-bone font-semibold">{post.authorNickname}</span>
            <span className="text-fog" aria-hidden="true">
              ·
            </span>
            <time dateTime={post.createdAt} className="text-fog">
              {formatDateTime(post.createdAt)}
            </time>
            {post.updatedAt !== post.createdAt && <span className="text-fog">(수정됨)</span>}
            {(mine || user?.admin) && (
              <span className="ml-auto flex gap-3">
                {mine && (
                  <Link to={`${postBase(post.category)}/${id}/edit`} className={textButton}>
                    수정
                  </Link>
                )}
                <button type="button" onClick={onRemove} className={textButton}>
                  삭제
                </button>
              </span>
            )}
          </div>
        </header>
        {post.imageUrl && (
          // 갤러리 글의 대표 이미지. 누르면 크게 본다.
          <button
            type="button"
            onClick={() => setZoomed(true)}
            className="mt-6 block max-w-full cursor-zoom-in"
            aria-label="이미지 크게 보기"
          >
            <img
              src={imageSrc(post.imageUrl)}
              alt={post.title}
              className="max-h-[70svh] max-w-full rounded border border-white/10 object-contain"
            />
          </button>
        )}
        <PostContent content={post.content} title={post.title} />
        <div className="flex justify-center border-t border-white/10 py-8">
          <button
            type="button"
            onClick={likePost}
            disabled={likePending}
            aria-pressed={post.liked}
            aria-label={post.liked ? '좋아요 취소' : '좋아요'}
            className={`inline-flex items-center gap-2 rounded-full border px-5 py-2.5 text-sm transition disabled:opacity-60 ${
              post.liked
                ? 'border-ember bg-ember/15 text-ember-light'
                : 'text-fog hover:border-ember-light hover:text-ember-light border-white/20'
            }`}
          >
            <Icon name="heart" className={`size-4 ${post.liked ? 'fill-current' : ''}`} />
            좋아요 {post.likeCount}
          </button>
        </div>
      </article>
      {zoomed && post.imageUrl && (
        <Lightbox
          src={imageSrc(post.imageUrl)}
          alt={post.title}
          onClose={() => setZoomed(false)}
          caption={<p className="text-bone/90">{post.content}</p>}
        />
      )}

      <section aria-label="댓글" className="border-t border-white/10 pt-8">
        <h3 className="text-base font-semibold">
          댓글 <span className="text-ember-light">{post.comments.length}</span>
        </h3>
        {post.comments.length > 0 && (
          <ul className="mt-4 divide-y divide-white/10 border-y border-white/10">
            {post.comments.map((comment) => (
              <CommentItem
                key={comment.id}
                comment={comment}
                user={user}
                run={run}
                onLoginNeeded={onLoginNeeded}
                onChange={(change) => updateComment(comment.id, change)}
                onDeleted={() =>
                  setComments((comments) => comments.filter((item) => item.id !== comment.id))
                }
              />
            ))}
          </ul>
        )}
        {user ? (
          <CommentForm
            onSubmit={async (content) =>
              run(async () => {
                const created = await boardApi.createComment(id, content);
                setComments((comments) => [...comments, created]);
              })
            }
          />
        ) : (
          <p className="text-fog mt-6 text-sm">
            <Link to="/login" state={loginReturn} className="text-ember-light hover:underline">
              로그인
            </Link>
            하면 댓글을 쓸 수 있습니다.
          </p>
        )}
      </section>
    </>
  );
}

function CommentItem({
  comment,
  user,
  run,
  onLoginNeeded,
  onChange,
  onDeleted,
}: {
  comment: Comment;
  user: AuthUser | null;
  run: (action: () => Promise<unknown>) => Promise<boolean>;
  onLoginNeeded: () => void;
  onChange: (change: (comment: Comment) => Comment) => void;
  onDeleted: () => void;
}) {
  const [editing, setEditing] = useState(false);
  const [likePending, setLikePending] = useState(false);
  const mine = user?.id === comment.authorId;

  const like = async () => {
    if (!user) {
      onLoginNeeded();
      return;
    }
    const wasLiked = comment.liked;
    setLikePending(true);
    await toggleLike(
      wasLiked,
      (change) => onChange((value) => ({ ...value, ...change(value) })),
      () => (wasLiked ? boardApi.unlikeComment(comment.id) : boardApi.likeComment(comment.id)),
      run,
    );
    setLikePending(false);
  };

  const remove = async () => {
    if (
      window.confirm('이 댓글을 삭제할까요?') &&
      (await run(() => boardApi.deleteComment(comment.id)))
    ) {
      onDeleted();
    }
  };

  return (
    <li className="py-5">
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs">
        <span className="text-bone font-semibold">{comment.authorNickname}</span>
        <time dateTime={comment.createdAt} className="text-fog">
          {formatDateTime(comment.createdAt)}
        </time>
        {(mine || user?.admin) && !editing && (
          <span className="ml-auto flex gap-3">
            {mine && (
              <button type="button" onClick={() => setEditing(true)} className={textButton}>
                수정
              </button>
            )}
            <button type="button" onClick={remove} className={textButton}>
              삭제
            </button>
          </span>
        )}
      </div>
      {editing ? (
        <CommentForm
          initial={comment.content}
          onCancel={() => setEditing(false)}
          onSubmit={async (content) => {
            const ok = await run(async () => {
              const saved = await boardApi.updateComment(comment.id, content);
              onChange(() => saved);
            });
            if (ok) setEditing(false);
            return ok;
          }}
        />
      ) : (
        <>
          <p className="text-bone/90 mt-2 text-sm leading-7 break-words whitespace-pre-wrap">
            {comment.content}
          </p>
          <button
            type="button"
            onClick={like}
            disabled={likePending}
            aria-pressed={comment.liked}
            aria-label={comment.liked ? '댓글 좋아요 취소' : '댓글 좋아요'}
            className={`mt-2 inline-flex items-center gap-1 text-xs transition disabled:opacity-60 ${
              comment.liked ? 'text-ember-light' : 'text-fog hover:text-ember-light'
            }`}
          >
            <Icon name="heart" className={`size-3.5 ${comment.liked ? 'fill-current' : ''}`} />
            {comment.likeCount}
          </button>
        </>
      )}
    </li>
  );
}

const COMMENT_MAX = 1000;

function CommentForm({
  initial = '',
  onSubmit,
  onCancel,
}: {
  initial?: string;
  onSubmit: (content: string) => Promise<boolean>;
  onCancel?: () => void;
}) {
  const [content, setContent] = useState(initial);
  const [pending, setPending] = useState(false);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setPending(true);
    if (await onSubmit(content)) {
      setContent('');
    }
    setPending(false);
  };

  return (
    <form onSubmit={handleSubmit} className={initial ? 'mt-3 space-y-2' : 'mt-6 space-y-2'}>
      <textarea
        aria-label="댓글"
        value={content}
        onChange={(event) => setContent(event.target.value)}
        maxLength={COMMENT_MAX}
        required
        placeholder="댓글을 입력하세요."
        className="border-line bg-ink text-bone focus:border-ember-light min-h-20 w-full rounded border px-3 py-2.5 text-sm leading-6 transition outline-none"
      />
      <CharCount length={content.length} max={COMMENT_MAX} className="-mt-1" />
      <div className="flex justify-end gap-2">
        {onCancel && (
          <Button variant="secondary" onClick={onCancel} className="px-4 py-2 text-sm">
            취소
          </Button>
        )}
        <Button type="submit" disabled={pending} className="px-4 py-2 text-sm">
          <span className="nudge-l">{initial ? '댓글 수정' : '댓글 등록'}</span>
        </Button>
      </div>
    </form>
  );
}
