// 데이터가 없거나 아직 백엔드가 없는 구역에 쓴다. 가짜 데이터 대신 이 상태를 보여 준다.
export function EmptyState({ title, detail }: { title: string; detail?: string }) {
  return (
    <div className="px-6 py-14 text-center">
      <p className="text-bone/80 font-semibold">{title}</p>
      {detail && <p className="text-fog mt-2 text-sm">{detail}</p>}
    </div>
  );
}
