import { useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { ImageDropzone } from '../components/ImageDropzone';
import { Lightbox } from '../components/Lightbox';
import { Icon } from '../components/Icon';
import { Page } from '../components/ui/Page';
import { Button } from '../components/ui/Button';
import { CharCount } from '../components/ui/CharCount';
import { EmptyState } from '../components/ui/EmptyState';
import { Pagination } from '../components/ui/Pagination';
import { useApi } from '../hooks/useApi';
import { useAuth } from '../lib/authContext';
import { media } from '../content';
import {
  boardApi,
  formatDate,
  galleryLabel,
  galleryTypes,
  imageSrc,
  pageIndex,
  type PostCategory,
  type PostSummary,
} from '../lib/site';
import { useLoginReturn } from '../hooks/useLoginReturn';

// 스크린샷·팬아트 갤러리. 글은 자유게시판과 같은 board_posts이며 category만 다르다.
export function Gallery() {
  const loginReturn = useLoginReturn();
  const { user } = useAuth();
  const [params, setParams] = useSearchParams();
  const type = galleryTypes.find((item) => item.value === params.get('type'))?.value;
  const page = pageIndex(params);
  // 올리거나 지우면 숫자를 올려 목록만 다시 받는다(페이지 새로고침 없음).
  const [version, setVersion] = useState(0);
  const [selected, setSelected] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  // 좋아요 표시(liked)는 보는 사람마다 달라 로그인·로그아웃하면 다시 불러온다.
  const state = useApi(
    () => boardApi.posts(page, type ?? 'gallery'),
    [page, type, version, user?.id],
  );
  const tabs = [{ value: undefined, label: '전체' }, ...galleryTypes];
  const items = state.status === 'ready' ? state.data.items : [];
  const current = selected === null ? null : items[selected];
  // 개발팀이 찍은 공식 스크린샷(public/media/). 전체·스크린샷 탭 첫 페이지에만 보인다.
  const showOfficial = type !== 'fanart' && page === 0;
  const [official, setOfficial] = useState<number | null>(null);

  const showUploadedImage = (category: PostCategory) => {
    if (page > 0 || (type && type !== category)) {
      setParams(type ? { type: category } : {});
    }
    setSelected(null);
    setVersion((value) => value + 1);
  };

  const remove = async (item: PostSummary) => {
    if (!window.confirm('이 이미지를 삭제할까요?')) return;
    setError(null);
    try {
      await boardApi.deletePost(String(item.id));
      setSelected(null);
      setVersion((value) => value + 1);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : '삭제하지 못했습니다.');
    }
  };

  return (
    <Page title="갤러리" lead="플레이 스크린샷과 팬아트를 올리고 함께 구경하세요.">
      <div className="mx-auto max-w-7xl px-4 pb-20 sm:px-6">
        {user ? (
          <UploadForm onUploaded={showUploadedImage} />
        ) : (
          <p className="text-fog mb-8 text-sm">
            <Link to="/login" state={loginReturn} className="text-ember-light hover:underline">
              로그인
            </Link>
            하면 스크린샷·팬아트를 올릴 수 있습니다.
          </p>
        )}

        <nav aria-label="갤러리 분류" className="flex border-b border-white/10">
          {tabs.map((tab) => (
            <Link
              key={tab.value ?? 'all'}
              to={tab.value ? `?type=${tab.value}` : '/gallery'}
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
            <EmptyState title="갤러리를 불러오지 못했습니다." detail={state.error.message} />
          )}
          {showOfficial && (
            <section aria-label="공식 스크린샷" className="pt-6">
              <h2 className="text-fog pb-3 text-xs">공식 스크린샷 {media.length}장</h2>
              <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4">
                {media.map((item, index) => (
                  <li key={item.src}>
                    <button
                      type="button"
                      onClick={() => setOfficial(index)}
                      className="group bg-ink block w-full overflow-hidden rounded-lg border border-white/10 text-left"
                    >
                      <img
                        src={item.src}
                        alt={item.alt}
                        loading="lazy"
                        className="aspect-square w-full object-cover transition duration-500 group-hover:scale-105"
                      />
                      <div className="px-3 py-2.5">
                        <p className="truncate text-sm">{item.alt}</p>
                        <p className="text-ember-light mt-1 text-xs">공식</p>
                      </div>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          )}
          {state.status === 'ready' &&
            (items.length ? (
              <>
                <p className="text-fog pt-6 pb-3 text-xs">총 {state.data.totalElements}장</p>
                <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4">
                  {items.map((item, index) => (
                    <li key={item.id}>
                      <button
                        type="button"
                        onClick={() => setSelected(index)}
                        className="group bg-ink block w-full overflow-hidden rounded-lg border border-white/10 text-left"
                      >
                        <img
                          src={imageSrc(item.imageUrl ?? '')}
                          alt={item.title}
                          loading="lazy"
                          className="aspect-square w-full object-cover transition duration-500 group-hover:scale-105"
                        />
                        <div className="px-3 py-2.5">
                          <p className="truncate text-sm">{item.content}</p>
                          <p className="text-fog mt-1 flex items-center gap-2 text-xs">
                            <span className="text-ember-light">{galleryLabel(item.category)}</span>
                            <span className="truncate">{item.authorNickname}</span>
                            <span className="ml-auto inline-flex shrink-0 items-center gap-1">
                              <Icon
                                name="heart"
                                className={`size-3 ${item.liked ? 'fill-current' : ''}`}
                              />
                              {item.likeCount}
                            </span>
                          </p>
                        </div>
                      </button>
                    </li>
                  ))}
                </ul>
              </>
            ) : (
              <EmptyState
                title={
                  page > 0
                    ? '해당 페이지에 이미지가 없습니다.'
                    : '아직 회원이 올린 이미지가 없습니다.'
                }
              />
            ))}
        </div>
        {error && (
          <p role="alert" className="text-ember-light mt-4 text-sm">
            {error}
          </p>
        )}
        {state.status === 'ready' && <Pagination page={page} totalPages={state.data.totalPages} />}
      </div>

      {official !== null && (
        <Lightbox
          src={media[official].src}
          alt={media[official].alt}
          onClose={() => setOfficial(null)}
          onPrev={() => setOfficial((official + media.length - 1) % media.length)}
          onNext={() => setOfficial((official + 1) % media.length)}
          caption={
            <p className="text-fog flex justify-between gap-4">
              <span className="text-bone/90">{media[official].alt}</span>
              <span>
                {official + 1} / {media.length}
              </span>
            </p>
          }
        />
      )}
      {current && selected !== null && (
        <Lightbox
          src={imageSrc(current.imageUrl ?? '')}
          alt={current.title}
          onClose={() => setSelected(null)}
          onPrev={
            items.length > 1
              ? () => setSelected((selected + items.length - 1) % items.length)
              : undefined
          }
          onNext={items.length > 1 ? () => setSelected((selected + 1) % items.length) : undefined}
          caption={
            <div className="flex flex-wrap items-start justify-between gap-x-6 gap-y-2">
              <div className="min-w-0 flex-1">
                <p className="text-bone/90 break-words whitespace-pre-wrap">{current.content}</p>
                <p className="text-fog mt-1.5 flex flex-wrap gap-x-3 text-xs">
                  <span className="text-ember-light">{galleryLabel(current.category)}</span>
                  <span>{current.authorNickname}</span>
                  <time dateTime={current.createdAt}>{formatDate(current.createdAt)}</time>
                  <span>
                    {selected + 1} / {items.length}
                  </span>
                </p>
              </div>
              <div className="flex shrink-0 gap-3 text-xs">
                <Link to={`/gallery/${current.id}`} className="text-fog hover:text-bone">
                  댓글 {current.commentCount} · 좋아요 {current.likeCount}
                </Link>
                {(user?.id === current.authorId || user?.admin) && (
                  <button
                    type="button"
                    onClick={() => remove(current)}
                    className="text-fog hover:text-ember-light"
                  >
                    삭제
                  </button>
                )}
              </div>
              {/* 확대 창은 모달이라 뒤쪽 페이지의 안내가 보이지 않는다. 실패 안내를 창 안에도 띄운다. */}
              {error && (
                <p role="alert" className="text-ember-light basis-full text-xs">
                  {error}
                </p>
              )}
            </div>
          }
        />
      )}
    </Page>
  );
}

const CAPTION_MAX = 100;

function UploadForm({ onUploaded }: { onUploaded: (category: PostCategory) => void }) {
  const [open, setOpen] = useState(false);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [captionLength, setCaptionLength] = useState(0);

  // 닫으면 폼 입력은 사라지므로(다시 열면 빈 폼) 글자 수와 오류 표시도 같이 비운다.
  const close = () => {
    setCaptionLength(0);
    setError(null);
    setOpen(false);
  };

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (pending) return;
    const form = event.currentTarget;
    setPending(true);
    setError(null);
    try {
      const post = await boardApi.createPost(new FormData(form));
      close();
      onUploaded(post.category);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : '올리지 못했습니다.');
    } finally {
      setPending(false);
    }
  };

  if (!open) {
    return (
      // 작성 버튼은 자유게시판·공지사항과 같이 오른쪽, 같은 크기로 둔다.
      <div className="mb-4 flex justify-end">
        <Button onClick={() => setOpen(true)} className="px-4 py-2 text-sm">
          <span className="nudge-r">이미지 올리기</span>
        </Button>
      </div>
    );
  }

  return (
    <form
      onSubmit={handleSubmit}
      className="border-line bg-surface/60 mb-8 space-y-4 rounded-lg border p-4 sm:p-5"
    >
      <div className="grid gap-4 sm:grid-cols-[10rem_1fr]">
        <label htmlFor="gallery-category" className="block">
          <span className="text-fog text-xs tracking-widest uppercase">분류</span>
          <select
            id="gallery-category"
            name="category"
            defaultValue="screenshot"
            className="border-line bg-ink text-bone focus:border-ember-light mt-1.5 block w-full rounded border px-3 py-2.5 outline-none"
          >
            {galleryTypes.map((item) => (
              <option key={item.value} value={item.value}>
                {item.label}
              </option>
            ))}
          </select>
        </label>
        <label htmlFor="gallery-caption" className="block">
          <span className="text-fog text-xs tracking-widest uppercase">설명</span>
          <input
            id="gallery-caption"
            name="content"
            maxLength={CAPTION_MAX}
            required
            onChange={(event) => setCaptionLength(event.target.value.length)}
            placeholder="어떤 장면인지 짧게 적어 주세요."
            className="border-line bg-ink text-bone focus:border-ember-light mt-1.5 w-full rounded border px-3 py-2.5 outline-none"
          />
          <CharCount length={captionLength} max={CAPTION_MAX} />
        </label>
      </div>
      <ImageDropzone required compact />
      {error && (
        <p role="alert" className="text-ember-light text-sm">
          {error}
        </p>
      )}
      <div className="flex justify-end gap-2">
        <Button variant="secondary" onClick={close} className="px-4 py-2 text-sm">
          취소
        </Button>
        <Button type="submit" disabled={pending} className="px-4 py-2 text-sm">
          {pending ? '올리는 중…' : '올리기'}
        </Button>
      </div>
    </form>
  );
}
