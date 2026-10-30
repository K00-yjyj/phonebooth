// 외부 아이콘 패키지 없이 쓰는 선 아이콘.
export type IconName = 'split' | 'phone' | 'bolt' | 'eye' | 'heart';

const paths: Record<IconName, string> = {
  split: 'M4 4h5l3 4-3 4H4M20 4h-5l-3 4 3 4h5M12 12v8',
  phone:
    'M5 4h4l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 6a2 2 0 0 1 2-2',
  bolt: 'M13 2 4 14h7l-1 8 9-12h-7l1-8z',
  eye: 'M3 3l18 18M10.6 10.6A2 2 0 0 0 13.4 13.4M9.9 5.1A10.9 10.9 0 0 1 12 5c5 0 9 4 10 7a11.6 11.6 0 0 1-3.2 4.4M6.3 6.3C4 7.8 2.6 10 2 12c1 3 5 7 10 7 1.4 0 2.7-.3 3.9-.8',
  heart: 'M12 20.5 4.4 13A4.6 4.6 0 0 1 11 6.5l1 1 1-1a4.6 4.6 0 0 1 6.6 6.5z',
};

export function Icon({ name, className = 'size-6' }: { name: IconName; className?: string }) {
  return (
    <svg
      className={className}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      <path d={paths[name]} />
    </svg>
  );
}
