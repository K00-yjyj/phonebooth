// 입력칸 오른쪽 아래의 "현재 글자수 / 최대 글자수".
export function CharCount({
  length,
  max,
  className = 'mt-1',
}: {
  length: number;
  max: number;
  className?: string;
}) {
  return (
    <p
      className={`text-right text-xs tabular-nums ${length >= max ? 'text-ember-light' : 'text-fog'} ${className}`}
    >
      {length.toLocaleString()} / {max.toLocaleString()}
    </p>
  );
}
