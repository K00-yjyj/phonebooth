import type { InputHTMLAttributes } from 'react';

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
      <input
        id={id}
        className="border-line bg-ink text-bone focus:border-ember-light mt-1.5 w-full rounded border px-3 py-2.5 transition outline-none"
        {...props}
      />
    </label>
  );
}
