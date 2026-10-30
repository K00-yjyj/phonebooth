import { useRef, useState, type ClipboardEvent, type DragEvent } from 'react';
import { IMAGE_MAX_BYTES } from './ImageDropzone';
import { PostContent } from './PostContent';
import { boardApi, firstInlineImage, inlineImageLine } from '../lib/site';

const ACCEPT = ['image/jpeg', 'image/png', 'image/webp', 'image/gif'];

// 본문 입력칸. 이미지를 끌어다 놓거나 붙여넣거나 버튼으로 고르면 바로 올리고, 커서 위치에
// ![](url) 한 줄을 넣는다. 글 화면은 그 줄을 이미지로 바꿔 보여 준다(splitContent).
export function ImageTextArea({
  id,
  name,
  label,
  defaultValue = '',
  maxLength,
  required,
}: {
  id: string;
  name: string;
  label: string;
  defaultValue?: string;
  maxLength: number;
  required?: boolean;
}) {
  const area = useRef<HTMLTextAreaElement>(null);
  const picker = useRef<HTMLInputElement>(null);
  const [value, setValue] = useState(defaultValue);
  const [dragging, setDragging] = useState(false);
  const [uploading, setUploading] = useState(0);
  const [error, setError] = useState<string | null>(null);

  const insertImages = async (files: File[]) => {
    const images = files.filter((file) => ACCEPT.includes(file.type));
    if (!images.length) {
      setError('JPG, PNG, WEBP, GIF 이미지만 넣을 수 있습니다.');
      return;
    }
    if (images.some((file) => file.size > IMAGE_MAX_BYTES)) {
      setError('이미지는 5MB 이하만 넣을 수 있습니다.');
      return;
    }
    setError(null);
    // 업로드 중에 커서가 움직여도 처음 놓은 자리에 넣는다.
    const at = area.current?.selectionStart ?? value.length;
    setUploading((count) => count + images.length);
    try {
      const urls = [];
      for (const file of images) {
        urls.push((await boardApi.uploadInlineImage(file)).url);
      }
      const block = urls.map(inlineImageLine).join('\n');
      setValue((current) => {
        const before = current.slice(0, at);
        const after = current.slice(at);
        const lead = before && !before.endsWith('\n') ? '\n' : '';
        const tail = after.startsWith('\n') ? '' : '\n';
        return `${before}${lead}${block}${tail}${after}`;
      });
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : '이미지를 올리지 못했습니다.');
    } finally {
      setUploading((count) => count - images.length);
    }
  };

  const onDrop = (event: DragEvent<HTMLTextAreaElement>) => {
    if (!event.dataTransfer.files.length) return;
    event.preventDefault();
    setDragging(false);
    void insertImages(Array.from(event.dataTransfer.files));
  };

  const onPaste = (event: ClipboardEvent<HTMLTextAreaElement>) => {
    const files = Array.from(event.clipboardData.files);
    if (!files.length) return;
    event.preventDefault();
    void insertImages(files);
  };

  return (
    <div>
      <div className="flex items-end justify-between gap-3">
        <label htmlFor={id} className="text-fog text-xs tracking-widest uppercase">
          {label}
        </label>
        <button
          type="button"
          onClick={() => picker.current?.click()}
          className="text-fog hover:text-bone text-xs transition"
        >
          + 이미지 넣기
        </button>
        <input
          ref={picker}
          type="file"
          accept={ACCEPT.join(',')}
          multiple
          className="sr-only"
          tabIndex={-1}
          aria-hidden="true"
          onChange={(event) => {
            void insertImages(Array.from(event.target.files ?? []));
            event.target.value = '';
          }}
        />
      </div>
      <textarea
        ref={area}
        id={id}
        name={name}
        value={value}
        onChange={(event) => setValue(event.target.value)}
        maxLength={maxLength}
        required={required}
        onDragOver={(event) => {
          if (event.dataTransfer.types.includes('Files')) {
            event.preventDefault();
            setDragging(true);
          }
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={onDrop}
        onPaste={onPaste}
        className={`bg-ink text-bone mt-1.5 min-h-64 w-full rounded border px-3 py-2.5 leading-relaxed transition outline-none ${
          dragging ? 'border-ember-light bg-ember/10' : 'border-line focus:border-ember-light'
        }`}
      />
      <p className="text-fog mt-1.5 text-xs">
        {uploading > 0
          ? `이미지 ${uploading}장 올리는 중…`
          : '이미지를 끌어다 놓거나 붙여넣으면 커서 위치에 들어갑니다. 5MB 이하.'}
      </p>
      {error && (
        <p role="alert" className="text-ember-light mt-1 text-xs">
          {error}
        </p>
      )}
      {/* 이미지를 넣으면 올라갈 모습을 바로 보여 준다. 글 상세와 같은 렌더링을 쓴다. */}
      {firstInlineImage(value) && (
        <section aria-label="미리보기" className="mt-4 border-t border-white/10 pt-4">
          <p className="text-fog text-xs tracking-widest uppercase">미리보기</p>
          <PostContent content={value} title="미리보기" />
        </section>
      )}
    </div>
  );
}
