import { Link } from 'react-router-dom';
import { release } from '../content';
import { useGameLaunch } from '../hooks/useGameLaunch';
import { useAuth } from '../lib/authContext';

// 포털 히어로의 큰 "GAME START" 원형 버튼과 그 아래 다운로드 탭, 계정 상태. 공포 분위기(녹슨 테두리, 꺼질 듯한 조명).
export function LaunchPanel() {
  const { start, notice } = useGameLaunch();
  const { user, logout } = useAuth();
  const downloadHref = release.downloadUrl ?? '#download';

  return (
    <div className="flex flex-col items-center">
      <div className="group relative">
        {/* 뒤쪽 붉은 빛. hover 때 커지며 깜빡인다. */}
        <div
          className="bg-ember/30 group-hover:animate-flicker group-hover:bg-ember-light/40 absolute inset-0 rounded-full blur-2xl transition duration-700 group-hover:scale-125"
          aria-hidden="true"
        />
        <button
          type="button"
          onClick={start}
          className="border-ember/70 text-bone group-hover:border-ember-light focus-visible:outline-ember-light relative flex size-44 flex-col items-center justify-center rounded-full border-4 bg-[radial-gradient(circle_at_50%_30%,_#5a1f1b_0%,_#2a0f0d_55%,_#0b0a0a_100%)] shadow-[0_0_40px_rgba(136,50,44,0.35),inset_0_0_40px_rgba(0,0,0,0.7)] transition duration-300 group-hover:scale-105 group-hover:shadow-[0_0_70px_rgba(192,70,60,0.6),inset_0_0_30px_rgba(0,0,0,0.6)] focus-visible:outline-2 focus-visible:outline-offset-4 sm:size-52"
        >
          <span
            className="border-ember-light/30 group-hover:border-ember-light/70 absolute inset-2 rounded-full border transition"
            aria-hidden="true"
          />
          <span className="font-display text-2xl leading-none tracking-[0.15em] transition duration-300 group-hover:tracking-[0.25em] sm:text-3xl">
            GAME
          </span>
          <span className="font-display mt-1 text-2xl leading-none tracking-[0.15em] transition duration-300 group-hover:tracking-[0.25em] sm:text-3xl">
            START
          </span>
        </button>

        <a
          href={downloadHref}
          download={release.downloadUrl ? true : undefined}
          className="border-ember/60 bg-ink text-bone/90 hover:border-ember-light hover:bg-ember hover:text-bone absolute -bottom-4 left-1/2 flex -translate-x-1/2 items-center gap-1.5 rounded-full border px-5 py-1.5 text-xs font-semibold tracking-widest shadow-lg transition"
        >
          다운로드
          <svg
            className="size-3"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2.5"
          >
            <path d="M6 9l6 6 6-6" />
          </svg>
        </a>
      </div>

      {notice && (
        <p role="status" className="text-ember-light mt-8 max-w-xs text-center text-sm">
          {notice}
        </p>
      )}

      <div className="mt-9 flex items-center gap-3 text-sm">
        {user ? (
          <>
            <span className="text-fog">
              <strong className="text-bone">{user.nickname}</strong> 님
            </span>
            <span className="text-line">|</span>
            <button type="button" onClick={logout} className="text-fog hover:text-bone">
              로그아웃
            </button>
          </>
        ) : (
          <>
            <Link
              to="/login"
              className="hover:border-ember-light hover:text-ember-light rounded border border-white/15 px-4 py-1.5 transition"
            >
              로그인
            </Link>
            <Link to="/signup" className="text-fog hover:text-bone transition">
              회원가입
            </Link>
          </>
        )}
      </div>
    </div>
  );
}
