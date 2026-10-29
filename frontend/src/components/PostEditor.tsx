import { useState, type FormEvent, type ReactNode } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Field, TextAreaField } from './ui/Field';
import { Button } from './ui/Button';
import { buttonClass } from './ui/buttonClass';

// 자유게시판 글·공지 작성과 수정 공통 폼. onSubmit은 저장 후 이동할 주소를 돌려준다.
export function PostEditor({
  initial,
  maxTitle,
  maxContent,
  cancelTo,
  extra,
  onSubmit,
}: {
  initial?: { title: string; content: string };
  maxTitle: number;
  maxContent: number;
  cancelTo: string;
  extra?: ReactNode;
  onSubmit: (form: FormData) => Promise<string>;
}) {
  const navigate = useNavigate();
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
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
      <TextAreaField
        id="content"
        name="content"
        label="내용"
        defaultValue={initial?.content}
        maxLength={maxContent}
        required
      />
      {error && (
        <p role="alert" className="text-ember-light text-sm">
          {error}
        </p>
      )}
      <div className="flex gap-3">
        <Button type="submit" disabled={pending}>
          {pending ? '저장 중…' : '저장'}
        </Button>
        <Link to={cancelTo} className={buttonClass('secondary')}>
          취소
        </Link>
      </div>
    </form>
  );
}
