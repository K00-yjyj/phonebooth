import {
  useLayoutEffect,
  useRef,
  useState,
  type ClipboardEvent,
  type DragEvent,
  type TextareaHTMLAttributes,
} from 'react';
import { IMAGE_MAX_BYTES } from './ImageDropzone';
import { CharCount } from './ui/CharCount';
import { NOT_AN_IMAGE, sniffImageType } from '../lib/imageType';
import { boardApi, imageSrc, INLINE_IMAGE_MAX, inlineImageLine, inlineImageUrl } from '../lib/site';

const ACCEPT = ['image/jpeg', 'image/png', 'image/webp', 'image/gif'];

type Block =
  { id: number; kind: 'text'; text: string } | { id: number; kind: 'image'; url: string };

let nextId = 0;
const textBlock = (text: string): Block => ({ id: nextId++, kind: 'text', text });
const imageBlock = (url: string): Block => ({ id: nextId++, kind: 'image', url });

// 저장 형식(이미지는 ![](url) 한 줄)을 글 칸·이미지 블록으로 나눈다. 이미지 앞뒤와 사이에는
// 항상 글 칸을 두어 어디든 이어 쓸 수 있게 한다.
function toBlocks(content: string): Block[] {
  const blocks: Block[] = [];
  let lines: string[] = [];
  const flush = () => {
    blocks.push(textBlock(lines.join('\n')));
    lines = [];
  };
  for (const line of content.split('\n')) {
    const url = inlineImageUrl(line);
    if (url) {
      flush();
      blocks.push(imageBlock(url));
    } else {
      lines.push(line);
    }
  }
  flush();
  return blocks;
}

// 블록 경계가 줄바꿈 하나다. 빈 글 칸은 빼서 쓸데없는 빈 줄이 생기지 않게 한다.
function toContent(blocks: Block[]) {
  return blocks
    .filter((block) => block.kind === 'image' || block.text)
    .map((block) => (block.kind === 'image' ? inlineImageLine(block.url) : block.text))
    .join('\n');
}

// 본문 입력칸. 쓰는 화면이 글 상세처럼 보이도록 이미지가 그 자리에 바로 보인다.
// 이미지를 끌어다 놓거나 붙여넣거나 버튼으로 고르면 바로 올리고 마지막 커서 위치에 넣는다.
// 폼에는 숨은 입력으로 기존과 같은 텍스트(이미지는 ![](url) 줄)를 보낸다.
export function ImageTextArea({
  id,
  name,
  label,
  defaultValue = '',
  maxLength,
  onUploadingChange,
}: {
  id: string;
  name: string;
  label: string;
  defaultValue?: string;
  maxLength: number;
  onUploadingChange: (uploading: boolean) => void;
}) {
  const picker = useRef<HTMLInputElement>(null);
  const uploadInProgress = useRef(false);
  const [blocks, setBlocks] = useState(() => toBlocks(defaultValue));
  // 이미지를 넣을 자리. 글 칸에서 커서가 움직일 때마다 기억한다.
  const caret = useRef<{ id: number; at: number } | null>(null);
  const [dragging, setDragging] = useState(false);
  const [uploading, setUploading] = useState(0);
  const [error, setError] = useState<string | null>(null);

  const content = toContent(blocks);
  const imageLimit = Math.max(
    INLINE_IMAGE_MAX,
    defaultValue.split('\n').filter(inlineImageUrl).length,
  );
  const firstTextId = blocks.find((block) => block.kind === 'text')?.id;

  const setText = (blockId: number, text: string) =>
    setBlocks((current) =>
      current.map((block) =>
        block.id === blockId && block.kind === 'text' ? { ...block, text } : block,
      ),
    );

  // 이미지를 빼면 앞뒤 글 칸을 하나로 합친다.
  const removeImage = (blockId: number) =>
    setBlocks((current) => {
      const index = current.findIndex((block) => block.id === blockId);
      const before = current[index - 1];
      const after = current[index + 1];
      if (before?.kind !== 'text' || after?.kind !== 'text') {
        return current.filter((block) => block.id !== blockId);
      }
      const text = [before.text, after.text].filter(Boolean).join('\n');
      return [...current.slice(0, index - 1), { ...before, text }, ...current.slice(index + 2)];
    });

  const insertImages = async (files: File[]) => {
    if (!files.length || uploadInProgress.current) return;
    uploadInProgress.current = true;
    const at = caret.current;
    setError(null);
    setUploading(files.length);
    onUploadingChange(true);
    try {
      const candidates = files.filter((file) => file.size <= IMAGE_MAX_BYTES);
      const oversized = files.find((file) => file.size > IMAGE_MAX_BYTES);
      const types = await Promise.all(
        candidates.map((file) => sniffImageType(file).catch(() => null)),
      );
      const images = candidates.filter((_, index) => types[index] !== null);
      const invalid = candidates.find((_, index) => types[index] === null);
      let uploadError = oversized
        ? `${oversized.name} · 이미지는 5MB 이하만 넣을 수 있습니다.`
        : null;
      if (invalid) uploadError ??= `${invalid.name} · ${NOT_AN_IMAGE}`;

      const imageCount = blocks.filter((block) => block.kind === 'image').length;
      if (imageCount + images.length > imageLimit) {
        setError(`이미지는 한 글에 ${imageLimit}장까지 넣을 수 있습니다.`);
        return;
      }
      const urls: string[] = [];
      for (const file of images) {
        try {
          urls.push((await boardApi.uploadInlineImage(file)).url);
        } catch (cause) {
          const message = cause instanceof Error ? cause.message : '이미지를 올리지 못했습니다.';
          uploadError ??= `${file.name} · ${message}`;
        }
      }
      if (urls.length) {
        const next = splitAndInsert(blocks, at, urls);
        if (toContent(next).length > maxLength) {
          setError(
            `이미지를 넣으면 ${maxLength.toLocaleString()}자를 넘습니다. 내용을 줄여 주세요.`,
          );
          return;
        }
        setBlocks(next);
      }
      setError(uploadError);
    } finally {
      uploadInProgress.current = false;
      setUploading(0);
      onUploadingChange(false);
    }
  };

  const onDrop = (event: DragEvent<HTMLDivElement>) => {
    if (!event.dataTransfer.files.length) return;
    event.preventDefault();
    setDragging(false);
    void insertImages(Array.from(event.dataTransfer.files));
  };

  const onPaste = (event: ClipboardEvent<HTMLDivElement>) => {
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
          disabled={uploading > 0}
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
      <input type="hidden" name={name} value={content} />
      <div
        onDragOver={(event) => {
          if (event.dataTransfer.types.includes('Files')) {
            event.preventDefault();
            setDragging(true);
          }
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={onDrop}
        onPaste={onPaste}
        // 글 칸 아래 빈 곳을 누르면 마지막 글 칸 끝에서 이어 쓴다.
        onClick={(event) => {
          if (event.target !== event.currentTarget) return;
          const areas = event.currentTarget.querySelectorAll('textarea');
          const last = areas[areas.length - 1];
          last?.focus();
          last?.setSelectionRange(last.value.length, last.value.length);
        }}
        className={`bg-ink text-bone mt-1.5 min-h-64 w-full cursor-text space-y-3 rounded border px-3 py-2.5 leading-relaxed transition ${
          dragging
            ? 'border-ember-light bg-ember/10'
            : 'border-line focus-within:border-ember-light'
        }`}
      >
        {blocks.map((block) =>
          block.kind === 'text' ? (
            <AutoTextArea
              key={block.id}
              id={block.id === firstTextId ? id : undefined}
              value={block.text}
              // 다른 칸까지 합친 글자수가 최대를 넘지 않게 이 칸의 남은 길이만 허용한다.
              maxLength={Math.max(0, maxLength - (content.length - block.text.length))}
              readOnly={uploading > 0}
              placeholder={blocks.length === 1 ? '내용을 입력하세요.' : undefined}
              onChange={(event) => setText(block.id, event.target.value)}
              onSelect={(event) =>
                (caret.current = { id: block.id, at: event.currentTarget.selectionStart })
              }
            />
          ) : (
            <figure key={block.id} className="group relative w-fit max-w-full">
              <img
                src={imageSrc(block.url)}
                alt="본문 이미지"
                className="max-h-[70svh] max-w-full rounded border border-white/10 object-contain"
              />
              <button
                type="button"
                onClick={() => removeImage(block.id)}
                disabled={uploading > 0}
                aria-label="이미지 빼기"
                className="bg-ink/80 text-bone hover:text-ember-light absolute top-2 right-2 rounded px-2 py-1 text-xs opacity-80 transition group-hover:opacity-100"
              >
                ✕ 빼기
              </button>
            </figure>
          ),
        )}
      </div>
      <div className="mt-1.5 flex items-start justify-between gap-3">
        <p className="text-fog text-xs">
          {uploading > 0
            ? `이미지 ${uploading}장 올리는 중…`
            : `이미지를 끌어다 놓거나 붙여넣으세요. ${imageLimit}장까지, 장당 5MB 이하.`}
        </p>
        <CharCount length={content.length} max={maxLength} className="shrink-0" />
      </div>
      {error && (
        <p role="alert" className="text-ember-light mt-1 text-xs">
          {error}
        </p>
      )}
    </div>
  );
}

// 커서가 있던 글 칸을 커서 자리에서 둘로 나누고 그 사이에 이미지를 넣는다. 커서를 모르면 맨 끝.
function splitAndInsert(blocks: Block[], at: { id: number; at: number } | null, urls: string[]) {
  let index = at ? blocks.findIndex((block) => block.id === at.id) : -1;
  if (index < 0) index = blocks.length - 1;
  const target = blocks[index];
  if (target.kind !== 'text') return blocks;
  const cut = at && at.id === target.id ? at.at : target.text.length;
  // 경계의 줄바꿈 하나는 블록 사이 줄바꿈이 대신한다.
  const before = target.text.slice(0, cut).replace(/\n$/, '');
  const after = target.text.slice(cut).replace(/^\n/, '');
  const inserted = urls.flatMap((url, i) =>
    i === 0 ? [imageBlock(url)] : [textBlock(''), imageBlock(url)],
  );
  return [
    ...blocks.slice(0, index),
    { ...target, text: before },
    ...inserted,
    textBlock(after),
    ...blocks.slice(index + 1),
  ];
}

// 내용만큼 늘어나는 테두리 없는 글 칸. 여러 개가 이어져 하나의 본문처럼 보인다.
function AutoTextArea({
  value,
  ...props
}: TextareaHTMLAttributes<HTMLTextAreaElement> & { value: string }) {
  const ref = useRef<HTMLTextAreaElement>(null);
  useLayoutEffect(() => {
    const area = ref.current;
    if (!area) return;
    area.style.height = 'auto';
    area.style.height = `${area.scrollHeight}px`;
  }, [value]);
  return (
    <textarea
      ref={ref}
      value={value}
      rows={1}
      className="placeholder:text-fog/60 block w-full resize-none overflow-hidden bg-transparent outline-none"
      {...props}
    />
  );
}
