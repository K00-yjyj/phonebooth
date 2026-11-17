import { Navigate, useLocation, useParams } from 'react-router-dom';
import { PostEditor } from '../components/PostEditor';
import { Page } from '../components/ui/Page';
import { EmptyState } from '../components/ui/EmptyState';
import { useApi } from '../hooks/useApi';
import { useAuth } from '../lib/authContext';
import { noticeTypes, siteApi, type NoticeType } from '../lib/site';

// 관리자 전용. /notices/write 는 새 공지, /notices/:id/edit 는 수정. 권한은 서버가 다시 확인한다.
export function NoticeWrite() {
  const { id } = useParams();
  const { user } = useAuth();
  const { pathname } = useLocation();
  const state = useApi(() => (id ? siteApi.notice(id) : Promise.resolve(undefined)), [id]);
  const title = id ? '공지 수정' : '공지 작성';

  // 비로그인은 글쓰기처럼 로그인으로 보내고, 로그인하면 이 주소로 돌아온다.
  if (!user) {
    return <Navigate to="/login" replace state={{ from: pathname }} />;
  }
  if (!user.admin) {
    return (
      <Page title={title}>
        <EmptyState title="관리자만 공지를 쓸 수 있습니다." />
      </Page>
    );
  }

  return (
    <Page title={title}>
      {state.status === 'loading' && (
        <p className="text-fog px-4 py-12 text-center">불러오는 중…</p>
      )}
      {state.status === 'error' && (
        <EmptyState title="공지를 불러오지 못했습니다." detail={state.error.message} />
      )}
      {state.status === 'ready' && (
        <PostEditor
          initial={state.data}
          maxTitle={200}
          maxContent={20000}
          cancelTo={id ? `/notices/${id}` : '/notices'}
          extra={
            <label htmlFor="type" className="block">
              <span className="text-fog text-xs tracking-widest uppercase">분류</span>
              <select
                id="type"
                name="type"
                defaultValue={state.data?.type ?? 'notice'}
                className="border-line bg-ink text-bone focus:border-ember-light mt-1.5 block rounded border px-3 py-2.5 outline-none"
              >
                {noticeTypes.map((type) => (
                  <option key={type.value} value={type.value}>
                    {type.label}
                  </option>
                ))}
              </select>
            </label>
          }
          onSubmit={async (form) => {
            const input = {
              type: String(form.get('type')) as NoticeType,
              title: String(form.get('title')),
              content: String(form.get('content')),
            };
            const saved = id
              ? await siteApi.updateNotice(id, input)
              : await siteApi.createNotice(input);
            return `/notices/${saved.id}`;
          }}
        />
      )}
    </Page>
  );
}
