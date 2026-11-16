// 버튼 모양 클래스. 컴포넌트가 아닌 곳(<a> 링크 등)에서도 같은 모양을 쓰기 위해 분리했다.
export type ButtonVariant = 'primary' | 'secondary';

// 테두리는 두 모양 모두 1px로 두어 같은 여백이면 높이가 같다(primary는 투명 테두리).
const base =
  'inline-flex items-center justify-center rounded border font-semibold transition disabled:cursor-not-allowed disabled:opacity-50';
// 기본 여백. Tailwind는 클래스 순서가 아니라 CSS 생성 순서로 이겨서 px-4를 넘겨도 px-7이 남는다.
// 그래서 호출하는 쪽이 여백을 넘기면 기본 여백을 빼고 그 값만 쓴다.
const defaultPadding = 'px-7 py-3.5';
const hasPadding = /(^|\s)p[xy]?-/;
const variants: Record<ButtonVariant, string> = {
  primary: 'border-transparent bg-ember text-bone shadow-lg shadow-ember/30 hover:bg-ember-light',
  secondary:
    'border-white/20 bg-white/5 text-bone backdrop-blur hover:border-white/50 hover:bg-white/10',
};

export function buttonClass(variant: ButtonVariant = 'primary', className = '') {
  const padding = hasPadding.test(className) ? '' : defaultPadding;
  return `${base} ${padding} ${variants[variant]} ${className}`;
}
