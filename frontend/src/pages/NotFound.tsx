import { Link, useLocation, useNavigate } from 'react-router-dom';
import { buttonClass } from '../components/ui/buttonClass';

// 없는 주소는 모두 여기로 온다(App의 * 경로). 끊긴 전화 회선처럼 보이게 한다.
export function NotFound() {
  const { pathname } = useLocation();
  const navigate = useNavigate();

  return (
    <main className="relative isolate flex min-h-svh items-center overflow-hidden pt-28 pb-20">
      <img
        src="/media/phone-ringing.webp"
        alt=""
        className="absolute inset-0 -z-20 size-full object-cover opacity-20"
      />
      <div
        className="from-ink via-ink/85 to-ink/40 absolute inset-0 -z-10 bg-gradient-to-t"
        aria-hidden="true"
      />
      {/* 다른 페이지와 같이 max-w-7xl 안쪽에 여백을 둬야 왼쪽 시작선(로고·제목)이 맞는다. */}
      <div className="mx-auto w-full max-w-7xl px-4 sm:px-6">
        <p className="font-display text-ember-light animate-flicker text-7xl tracking-widest sm:text-9xl">
          404
        </p>
        <p className="text-fog mt-6 text-xs tracking-[0.3em] uppercase">Signal lost</p>
        <h1 className="mt-3 text-3xl font-bold tracking-tight sm:text-4xl">
          페이지를 찾을 수 없습니다.
        </h1>
        <p className="text-bone/75 mt-4 max-w-xl leading-relaxed">
          이 구역은 공장 지도에 없습니다. 회선이 끊긴 수화기 너머로 아무도 대답하지 않네요. 괴물이
          오기 전에 아는 길로 돌아가세요.
        </p>
        <p className="text-fog mt-3 font-mono text-xs break-all">요청한 주소: {pathname}</p>
        <div className="mt-8 flex flex-wrap gap-3">
          <Link to="/" className={buttonClass('primary', 'px-5 py-2.5 text-sm')}>
            <span className="nudge-r">메인으로 탈출하기</span>
          </Link>
          <button
            type="button"
            onClick={() => navigate(-1)}
            className={buttonClass('secondary', 'px-5 py-2.5 text-sm')}
          >
            <span className="nudge-l">이전 화면으로</span>
          </button>
        </div>
      </div>
    </main>
  );
}
