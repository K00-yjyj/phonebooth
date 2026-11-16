import { useState, type InputHTMLAttributes, type TextareaHTMLAttributes } from 'react';
import { CharCount } from './CharCount';

const inputClass =
  'border-line bg-ink text-bone focus:border-ember-light mt-1.5 w-full rounded border px-3 py-2.5 transition outline-none';

// 로그인·회원가입 등 폼 입력 한 줄. 라벨과 입력을 묶고 같은 모양을 쓴다.
export function Field({
  label,
  id,
  className = '',
  ...props
}: InputHTMLAttributes<HTMLInputElement> & { label: string; id: string }) {
  return (
    <label htmlFor={id} className={`block ${className}`}>
      <span className="text-fog text-xs tracking-widest uppercase">{label}</span>
      <input id={id} className={inputClass} {...props} />
    </label>
  );
}

// 게시글 본문처럼 여러 줄 입력. maxLength가 있으면 오른쪽 아래에 글자수를 보여 준다.
export function TextAreaField({
  label,
  id,
  className = '',
  onChange,
  ...props
}: TextareaHTMLAttributes<HTMLTextAreaElement> & { label: string; id: string }) {
  const [length, setLength] = useState(String(props.value ?? props.defaultValue ?? '').length);
  return (
    <label htmlFor={id} className={`block ${className}`}>
      <span className="text-fog text-xs tracking-widest uppercase">{label}</span>
      <textarea
        id={id}
        className={`${inputClass} min-h-64 leading-relaxed`}
        onChange={(event) => {
          setLength(event.target.value.length);
          onChange?.(event);
        }}
        {...props}
      />
      {props.maxLength !== undefined && <CharCount length={length} max={props.maxLength} />}
    </label>
  );
}
