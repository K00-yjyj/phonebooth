import { useState, type FormEvent, type ReactNode } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Field, TextAreaField } from './ui/Field';
import { ImageTextArea } from './ImageTextArea';
import { Button } from './ui/Button';
import { buttonClass } from './ui/buttonClass';

// 자유게시판 글·공지 작성과 수정 공통 폼. onSubmit은 저장 후 이동할 주소를 돌려준다.
// extra는 제목 위(분류 선택 등), footer는 내용 아래(이미지 첨부 등)에 들어간다.
// inlineImages면 내용 칸에 이미지를 끌어다 놓아 원하는 위치에 넣을 수 있다.
export function PostEditor({
  initial,
  maxTitle,
  maxContent,
  cancelTo,
  extra,
  footer,
  inlineImages = false,
  onSubmit,
}: {
  initial?: { title: string; content: string };
  maxTitle: number;
  maxContent: number;
  cancelTo: string;
  extra?: ReactNode;
  footer?: ReactNode;
  inlineImages?: boolean;
  onSubmit: (form: FormData) => Promise<string>;
}) {
  const navigate = useNavigate();
  const [pending, setPending] = useState(false);
  const [uploadingImages, setUploadingImages] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (pending || uploadingImages) return;
    setPending(true);
    setError(null);
    try {
      navigate(await onSubmit(new FormData(event.currentTarget)));
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : '저장하지 못했습니다.');
      setPending(false);
    }
  };

  return (
    <form onSubmit={handleSubmit} className="mx-auto max-w-7xl space-y-5 px-4 pb-20 sm:px-6">
      {extra}
      <Field
        id="title"
        name="title"
        label="제목"
        defaultValue={initial?.title}
        maxLength={maxTitle}
        required
      />
      {inlineImages ? (
        <ImageTextArea
          id="content"
          name="content"
          label="내용"
          defaultValue={initial?.content}
          maxLength={maxContent}
          onUploadingChange={setUploadingImages}
        />
      ) : (
        <TextAreaField
          id="content"
          name="content"
          label="내용"
          defaultValue={initial?.content}
          maxLength={maxContent}
          required
        />
      )}
      {footer}
      {error && (
        <p role="alert" className="text-ember-light text-sm">
          {error}
        </p>
      )}
      <div className="flex gap-3">
        <Button type="submit" disabled={pending || uploadingImages}>
          <span className="nudge-l">{pending ? '저장 중…' : '저장'}</span>
        </Button>
        <Link to={cancelTo} className={buttonClass('secondary')}>
          취소
        </Link>
      </div>
    </form>
  );
}
