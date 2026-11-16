import { Link } from 'react-router-dom';
import { useGameLaunch } from '../hooks/useGameLaunch';
import { useRelease } from '../hooks/useRelease';
import { useAuth } from '../lib/authContext';
import { useLoginReturn } from '../hooks/useLoginReturn';

// 큰 "GAME START" 원형 버튼, 아래 다운로드 탭, 계정 상태. 공포 분위기(녹슨 테두리, 계속 퍼지는 붉은 파장).
// layout="row" 면 버튼 오른쪽에 계정 상태를 두고(히어로), "column" 이면 아래에 둔다.
export function LaunchPanel({ layout = 'column' }: { layout?: 'row' | 'column' }) {
  const loginReturn = useLoginReturn();
  const { start, notice } = useGameLaunch();
  const { user, logout } = useAuth();
  const state = useRelease();
  const release = state.status === 'ready' ? state.data : null;
  const downloadHref = release?.downloadUrl ?? '/download';
  const row = layout === 'row';

  const account = user ? (
    <>
      <span className="text-fog">
        <strong className="text-bone">{user.nickname}</strong> 님
      </span>
      <button type="button" onClick={logout} className="text-fog hover:text-bone">
        로그아웃
      </button>
    </>
  ) : (
    <>
      <Link
        to="/login"
        state={loginReturn}
        className="hover:border-ember-light hover:text-ember-light rounded border border-white/15 px-4 pt-[7px] pb-1.5 transition"
      >
        로그인
      </Link>
      <Link to="/signup" state={loginReturn} className="text-fog hover:text-bone transition">
        회원가입
      </Link>
    </>
  );

  return (
    <div
      className={
        row
          ? 'flex flex-col items-center gap-6 sm:flex-row sm:gap-8'
          : 'flex flex-col items-center gap-6'
      }
    >
      <div className="group relative mb-4 shrink-0">
        <span
          className="animate-ripple border-ember-light/60 absolute inset-0 rounded-full border-2"
          aria-hidden="true"
        />
        <span
          className="animate-ripple border-ember-light/60 absolute inset-0 rounded-full border-2 [animation-delay:1.4s]"
          aria-hidden="true"
        />
        <span
          className="animate-flicker bg-ember/35 group-hover:bg-ember-light/45 absolute inset-0 rounded-full blur-2xl transition duration-500 group-hover:scale-125"
          aria-hidden="true"
        />

        <button
          type="button"
          onClick={start}
          className="border-ember/70 text-bone group-hover:border-ember-light focus-visible:outline-ember-light relative flex size-40 flex-col items-center justify-center rounded-full border-4 bg-[radial-gradient(circle_at_50%_30%,_#5a1f1b_0%,_#2a0f0d_55%,_#0b0a0a_100%)] shadow-[0_0_40px_rgba(136,50,44,0.35),inset_0_0_40px_rgba(0,0,0,0.7)] transition duration-300 group-hover:scale-105 group-hover:shadow-[0_0_70px_rgba(192,70,60,0.6),inset_0_0_30px_rgba(0,0,0,0.6)] focus-visible:outline-2 focus-visible:outline-offset-4 sm:size-44"
        >
          <span
            className="border-ember-light/30 group-hover:border-ember-light/70 absolute inset-2 rounded-full border transition"
            aria-hidden="true"
          />
          <span className="font-display text-2xl leading-none tracking-[0.15em]">GAME</span>
          <span className="font-display mt-1 text-2xl leading-none tracking-[0.15em]">START</span>
        </button>

        <a
          href={downloadHref}
          download={release ? true : undefined}
          className="border-ember/60 bg-ink text-bone/90 hover:border-ember-light hover:bg-ember hover:text-bone absolute inset-x-0 -bottom-3.5 mx-auto flex w-fit items-center gap-1.5 rounded-full border pt-[7px] pr-5 pb-1.5 pl-[21px] text-xs font-semibold tracking-widest whitespace-nowrap shadow-lg transition"
        >
          다운로드
          {/* 아이콘 안쪽 여백(좌우 약 2.4px)만큼 오른쪽이 넓어 보여 당기고, 왼쪽 여백을 1px 더 줘 글자 가운데를 맞춘다. */}
          <svg
            className="-mr-[2px] size-3"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2.5"
          >
            <path d="M6 9l6 6 6-6" />
          </svg>
        </a>
      </div>

      <div
        className={
          row
            ? 'flex min-w-0 flex-col items-center gap-3 text-sm sm:items-start'
            : 'flex flex-col items-center gap-3 text-sm'
        }
      >
        <div className="flex items-center gap-3">{account}</div>
        <p
          className={
            row ? 'text-fog text-center text-xs sm:text-left' : 'text-fog text-center text-xs'
          }
        >
          로그인하면 전적이 내 계정에 남습니다. 로그인 없이 게스트로 플레이할 수 있습니다.
        </p>
        {notice && (
          <p role="status" className="text-ember-light max-w-xs text-sm">
            {notice}
          </p>
        )}
      </div>
    </div>
  );
}
