import { requirements } from '../content';

// 게임 파일이 서버 downloads/ 에 올라가면 href를 연결하고 disabled를 뺀다.
export function Download() {
  return (
    <section id="download" className="border-line/60 border-t">
      <div className="mx-auto max-w-6xl px-4 py-16 sm:px-6 sm:py-24">
        <div className="bg-surface border-line grid grid-cols-1 gap-10 rounded-lg border p-6 sm:p-10 lg:grid-cols-5">
          <div className="lg:col-span-3">
            <p className="text-ember-light text-xs font-semibold tracking-[0.3em] uppercase">
              다운로드
            </p>
            <h2 className="mt-3 text-3xl font-bold tracking-tight sm:text-4xl">
              공장에 들어갈 준비
            </h2>
            <p className="text-fog mt-4 leading-relaxed">
              게임 파일은 준비 중입니다. 공개되면 이 버튼으로 설치 파일을 받을 수 있습니다.
            </p>
            <button
              type="button"
              disabled
              className="bg-ember mt-8 w-full rounded px-6 py-3 font-semibold opacity-50 sm:w-auto"
            >
              준비 중
            </button>
          </div>

          <dl className="border-line/60 grid grid-cols-1 gap-4 border-t pt-8 lg:col-span-2 lg:border-t-0 lg:border-l lg:pt-0 lg:pl-10">
            {requirements.map((item) => (
              <div key={item.label}>
                <dt className="text-fog text-xs tracking-widest uppercase">{item.label}</dt>
                <dd className="mt-1 text-sm">{item.value}</dd>
              </div>
            ))}
          </dl>
        </div>
      </div>
    </section>
  );
}
