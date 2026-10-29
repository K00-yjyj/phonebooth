import { useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { Page } from '../components/ui/Page';
import { EmptyState } from '../components/ui/EmptyState';
import { Button } from '../components/ui/Button';
import { buttonClass } from '../components/ui/buttonClass';
import { useApi } from '../hooks/useApi';
import { useAuth } from '../lib/authContext';
import type { AuthUser } from '../lib/authStorage';
import { boardApi, formatDateTime, type Comment } from '../lib/site';

const smallButton = 'text-fog hover:text-bone text-xs';

export function BoardPost() {
  const { id = '' } = useParams();
  const { user } = useAuth();
  const navigate = useNavigate();
  // 댓글을 쓰거나 지우면 숫자를 올려 글을 다시 불러온다.
  const [version, setVersion] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const state = useApi(() => boardApi.post(id), [id, version]);
  const reload = () => setVersion((value) => value + 1);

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
      navigate('/board');
    }
  };

  return (
    <Page title="자유게시판">
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        {state.status === 'loading' && <p className="text-fog py-12">불러오는 중…</p>}
        {state.status === 'error' && (
          <EmptyState
            title={
              state.error.status === 404 ? '글을 찾을 수 없습니다.' : '글을 불러오지 못했습니다.'
            }
            detail={state.error.status === 404 ? '삭제된 글입니다.' : state.error.message}
          />
        )}
        {state.status === 'ready' && (
          <>
            <article>
              <header className="border-y border-white/10 py-7">
                <h2 className="text-2xl font-semibold break-words sm:text-3xl">
                  {state.data.title}
                </h2>
                <div className="text-fog mt-4 flex flex-wrap gap-4 text-xs">
                  <span className="text-bone">{state.data.authorNickname}</span>
                  <time dateTime={state.data.createdAt}>
                    {formatDateTime(state.data.createdAt)}
                  </time>
                  {state.data.updatedAt !== state.data.createdAt && <span>수정됨</span>}
                  {user?.id === state.data.authorId && (
                    <Link to={`/board/${id}/edit`} className={smallButton}>
                      수정
                    </Link>
                  )}
                  {(user?.id === state.data.authorId || user?.admin) && (
                    <button type="button" onClick={removePost} className={smallButton}>
                      삭제
                    </button>
                  )}
                </div>
              </header>
              <div className="text-bone/85 min-h-48 py-10 leading-loose break-words whitespace-pre-wrap">
                {state.data.content}
              </div>
            </article>

            <section aria-label="댓글" className="border-t border-white/10 pt-6">
              <h3 className="text-sm font-semibold">댓글 {state.data.comments.length}</h3>
              <ul className="mt-4 divide-y divide-white/5">
                {state.data.comments.map((comment) => (
                  <CommentItem
                    key={comment.id}
                    comment={comment}
                    user={user}
                    run={run}
                    onChanged={reload}
                  />
                ))}
              </ul>
              {user ? (
                <CommentForm
                  onSubmit={async (content) => {
                    const ok = await run(() => boardApi.createComment(id, content));
                    if (ok) reload();
                    return ok;
                  }}
                />
              ) : (
                <p className="text-fog mt-4 text-sm">
                  <Link to="/login" className="text-ember-light hover:underline">
                    로그인
                  </Link>
                  하면 댓글을 쓸 수 있습니다.
                </p>
              )}
            </section>
          </>
        )}
        {error && (
          <p role="alert" className="text-ember-light mt-4 text-sm">
            {error}
          </p>
        )}
        <div className="mt-6 border-t border-white/10 pt-6">
          <Link to="/board" className={buttonClass('secondary')}>
            목록으로
          </Link>
        </div>
      </div>
    </Page>
  );
}

function CommentItem({
  comment,
  user,
  run,
  onChanged,
}: {
  comment: Comment;
  user: AuthUser | null;
  run: (action: () => Promise<unknown>) => Promise<boolean>;
  onChanged: () => void;
}) {
  const [editing, setEditing] = useState(false);
  const mine = user?.id === comment.authorId;

  const remove = async () => {
    if (
      window.confirm('이 댓글을 삭제할까요?') &&
      (await run(() => boardApi.deleteComment(comment.id)))
    ) {
      onChanged();
    }
  };

  return (
    <li className="py-4">
      <div className="text-fog flex flex-wrap items-center gap-3 text-xs">
        <span className="text-bone">{comment.authorNickname}</span>
        <time dateTime={comment.createdAt}>{formatDateTime(comment.createdAt)}</time>
        {mine && !editing && (
          <button type="button" onClick={() => setEditing(true)} className={smallButton}>
            수정
          </button>
        )}
        {(mine || user?.admin) && (
          <button type="button" onClick={remove} className={smallButton}>
            삭제
          </button>
        )}
      </div>
      {editing ? (
        <CommentForm
          initial={comment.content}
          onCancel={() => setEditing(false)}
          onSubmit={async (content) => {
            const ok = await run(() => boardApi.updateComment(comment.id, content));
            if (ok) {
              setEditing(false);
              onChanged();
            }
            return ok;
          }}
        />
      ) : (
        <p className="text-bone/85 mt-2 text-sm leading-relaxed break-words whitespace-pre-wrap">
          {comment.content}
        </p>
      )}
    </li>
  );
}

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
    <form onSubmit={handleSubmit} className="mt-4 space-y-2">
      <textarea
        aria-label="댓글"
        value={content}
        onChange={(event) => setContent(event.target.value)}
        maxLength={1000}
        required
        placeholder="댓글을 입력하세요."
        className="border-line bg-ink text-bone focus:border-ember-light min-h-20 w-full rounded border px-3 py-2.5 text-sm transition outline-none"
      />
      <div className="flex gap-2">
        <Button type="submit" disabled={pending} className="px-4 py-2 text-sm">
          {initial ? '댓글 수정' : '댓글 등록'}
        </Button>
        {onCancel && (
          <Button variant="secondary" onClick={onCancel} className="px-4 py-2 text-sm">
            취소
          </Button>
        )}
      </div>
    </form>
  );
}
