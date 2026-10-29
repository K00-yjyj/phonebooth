// 버튼 모양 클래스. 컴포넌트가 아닌 곳(<a> 링크 등)에서도 같은 모양을 쓰기 위해 분리했다.
export type ButtonVariant = 'primary' | 'secondary';

const base =
  'inline-flex items-center justify-center rounded px-7 py-3.5 font-semibold transition disabled:cursor-not-allowed disabled:opacity-50';
const variants: Record<ButtonVariant, string> = {
  primary: 'bg-ember text-bone shadow-lg shadow-ember/30 hover:bg-ember-light',
  secondary:
    'border border-white/20 bg-white/5 text-bone backdrop-blur hover:border-white/50 hover:bg-white/10',
};

export function buttonClass(variant: ButtonVariant = 'primary', className = '') {
  return `${base} ${variants[variant]} ${className}`;
}
