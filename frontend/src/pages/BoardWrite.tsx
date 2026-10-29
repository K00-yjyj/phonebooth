import { Link, useParams } from 'react-router-dom';
import { PostEditor } from '../components/PostEditor';
import { Page } from '../components/ui/Page';
import { EmptyState } from '../components/ui/EmptyState';
import { useApi } from '../hooks/useApi';
import { useAuth } from '../lib/authContext';
import { boardApi } from '../lib/site';

// /board/write 는 새 글, /board/:id/edit 는 수정.
export function BoardWrite() {
  const { id } = useParams();
  const { user } = useAuth();
  const state = useApi(() => (id ? boardApi.post(id) : Promise.resolve(undefined)), [id]);
  const title = id ? '글 수정' : '글쓰기';

  if (!user) {
    return (
      <Page title={title}>
        <EmptyState title="로그인이 필요합니다." />
        <p className="text-center text-sm">
          <Link to="/login" className="text-ember-light hover:underline">
            로그인하러 가기
          </Link>
        </p>
      </Page>
    );
  }

  return (
    <Page title={title}>
      {state.status === 'loading' && (
        <p className="text-fog px-4 py-12 text-center">불러오는 중…</p>
      )}
      {state.status === 'error' && (
        <EmptyState title="글을 불러오지 못했습니다." detail={state.error.message} />
      )}
      {state.status === 'ready' &&
        (state.data && state.data.authorId !== user.id ? (
          <EmptyState title="본인 글만 수정할 수 있습니다." />
        ) : (
          <PostEditor
            initial={state.data}
            maxTitle={100}
            maxContent={5000}
            cancelTo={id ? `/board/${id}` : '/board'}
            onSubmit={async (form) => {
              const input = {
                title: String(form.get('title')),
                content: String(form.get('content')),
              };
              const saved = id
                ? await boardApi.updatePost(id, input)
                : await boardApi.createPost(input);
              return `/board/${saved.id}`;
            }}
          />
        ))}
    </Page>
  );
}
