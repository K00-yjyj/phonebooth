import { Link, useParams } from 'react-router-dom';
import { ImageDropzone } from '../components/ImageDropzone';
import { PostEditor } from '../components/PostEditor';
import { Page } from '../components/ui/Page';
import { EmptyState } from '../components/ui/EmptyState';
import { useApi } from '../hooks/useApi';
import { useAuth } from '../lib/authContext';
import { boardApi, imageSrc } from '../lib/site';

// /board/write 는 새 글, /board/:id/edit 는 수정.
// 자유게시판 글은 내용 중간에 이미지를 넣고, 갤러리 글(스크린샷·팬아트)은 대표 이미지 하나와 짧은 설명이다.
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
          <Editor id={id} post={state.data} />
        ))}
    </Page>
  );
}

function Editor({ id, post }: { id?: string; post?: Awaited<ReturnType<typeof boardApi.post>> }) {
  const gallery = !!post && post.category !== 'free';
  return (
    <PostEditor
      initial={post}
      maxTitle={100}
      maxContent={gallery ? 100 : 5000}
      cancelTo={id ? `/board/${id}` : '/board'}
      inlineImages={!gallery}
      footer={
        gallery && (
          <div>
            <span className="text-fog text-xs tracking-widest uppercase">이미지</span>
            <div className="mt-1.5">
              <ImageDropzone initialUrl={post.imageUrl ? imageSrc(post.imageUrl) : null} required />
            </div>
          </div>
        )
      }
      onSubmit={async (form) => {
        const saved = id ? await boardApi.updatePost(id, form) : await boardApi.createPost(form);
        return `/board/${saved.id}`;
      }}
    />
  );
}
