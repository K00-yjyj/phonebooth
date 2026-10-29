import type { AnchorHTMLAttributes, ButtonHTMLAttributes } from 'react';
import { buttonClass, type ButtonVariant } from './buttonClass';

// 링크처럼 쓰는 버튼. 다운로드 링크가 생기면 href만 넘기면 된다.
export function ButtonLink({
  variant = 'primary',
  className = '',
  ...props
}: AnchorHTMLAttributes<HTMLAnchorElement> & { variant?: ButtonVariant }) {
  return <a className={buttonClass(variant, className)} {...props} />;
}

export function Button({
  variant = 'primary',
  className = '',
  type = 'button',
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & { variant?: ButtonVariant }) {
  return <button type={type} className={buttonClass(variant, className)} {...props} />;
}
