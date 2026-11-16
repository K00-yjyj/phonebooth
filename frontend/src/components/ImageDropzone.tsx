import { useEffect, useRef, useState, type DragEvent } from 'react';
import { NOT_AN_IMAGE, sniffImageType } from '../lib/imageType';

export const IMAGE_MAX_BYTES = 5 * 1024 * 1024;
const ACCEPT = ['image/jpeg', 'image/png', 'image/webp', 'image/gif'];

// 이미지를 끌어다 놓거나 클릭해서 고르는 영역. 폼의 <input name={name}> 으로 전송되므로
// FormData(form) 그대로 서버에 보내면 된다. 수정 화면에서 기존 이미지를 떼면 removeImage=true 를 함께 보낸다.
export function ImageDropzone({
  name = 'image',
  initialUrl = null,
  required = false,
  compact = false,
}: {
  name?: string;
  initialUrl?: string | null;
  required?: boolean;
  compact?: boolean;
}) {
  const input = useRef<HTMLInputElement>(null);
  const selectedFile = useRef<File | null>(null);
  const selection = useRef(0);
  const [preview, setPreview] = useState<string | null>(initialUrl);
  const [picked, setPicked] = useState(false);
  const [dragging, setDragging] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // 고른 파일의 미리보기 URL은 바뀔 때마다 해제한다.
  useEffect(() => {
    if (!picked || !preview) return;
    return () => URL.revokeObjectURL(preview);
  }, [picked, preview]);

  const restoreSelection = () => {
    if (!input.current) return;
    const transfer = new DataTransfer();
    if (selectedFile.current) transfer.items.add(selectedFile.current);
    input.current.files = transfer.files;
  };

  const accept = async (files: FileList | null) => {
    const file = files?.[0];
    if (!file) return;
    const selectionId = ++selection.current;
    restoreSelection();
    if (files.length > 1) {
      setError('이미지는 한 번에 1장만 첨부할 수 있습니다.');
      return;
    }
    if (file.size > IMAGE_MAX_BYTES) {
      setError('이미지는 5MB 이하만 올릴 수 있습니다.');
      return;
    }
    const type = await sniffImageType(file).catch(() => null);
    if (selection.current !== selectionId) return;
    if (!type) {
      setError(NOT_AN_IMAGE);
      return;
    }
    selectedFile.current = file;
    restoreSelection();
    setError(null);
    setPicked(true);
    setPreview(URL.createObjectURL(file));
  };

  const clear = () => {
    selection.current++;
    selectedFile.current = null;
    if (input.current) input.current.value = '';
    setPicked(false);
    setPreview(null);
    setError(null);
  };

  const onDrop = (event: DragEvent<HTMLDivElement>) => {
    event.preventDefault();
    setDragging(false);
    void accept(event.dataTransfer.files);
  };

  const removedExisting = initialUrl !== null && preview === null;

  return (
    <div className="space-y-2">
      <div
        onDragOver={(event) => {
          event.preventDefault();
          setDragging(true);
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={onDrop}
        className={`relative rounded-lg border-2 border-dashed transition ${
          dragging ? 'border-ember-light bg-ember/10' : 'border-line bg-ink hover:border-white/30'
        }`}
      >
        <input
          ref={input}
          type="file"
          name={name}
          accept={ACCEPT.join(',')}
          required={required && !preview}
          onChange={(event) => void accept(event.target.files)}
          className="sr-only"
          aria-label="이미지 파일"
        />
        {/* 기존 이미지를 떼고 새 파일을 고르지 않았을 때만 서버에 알린다. */}
        {removedExisting && <input type="hidden" name="removeImage" value="true" />}
        {preview ? (
          <div className="p-3">
            <img
              src={preview}
              alt="올릴 이미지 미리보기"
              className={`mx-auto rounded object-contain ${compact ? 'max-h-48' : 'max-h-80'}`}
            />
            <div className="mt-3 flex justify-center gap-4 text-xs">
              <button
                type="button"
                onClick={() => input.current?.click()}
                className="text-fog hover:text-bone"
              >
                다른 이미지
              </button>
              <button type="button" onClick={clear} className="text-fog hover:text-ember-light">
                {required ? '선택 취소' : '이미지 빼기'}
              </button>
            </div>
          </div>
        ) : (
          <button
            type="button"
            onClick={() => input.current?.click()}
            className={`text-fog hover:text-bone flex w-full flex-col items-center justify-center gap-1 text-sm ${
              compact ? 'py-6' : 'py-10'
            }`}
          >
            <span className="text-bone">이미지를 여기에 끌어다 놓거나 클릭해서 선택</span>
            <span className="text-xs">JPG · PNG · WEBP · GIF 1장, 5MB 이하</span>
          </button>
        )}
      </div>
      {error && (
        <p role="alert" className="text-ember-light text-xs">
          {error}
        </p>
      )}
    </div>
  );
}
