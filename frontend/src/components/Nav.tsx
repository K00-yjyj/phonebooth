import { useState } from 'react';
import { Link, NavLink } from 'react-router-dom';
import { navLinks, site } from '../content';
import { GameStartButton } from './GameStartButton';
import { TopBar } from './TopBar';
import { buttonClass } from './ui/buttonClass';

export function Nav() {
  const [open, setOpen] = useState(false);

  return (
    <header className="bg-ink/80 fixed inset-x-0 top-0 z-30 flex max-h-dvh flex-col backdrop-blur-md">
      <TopBar />
      <nav className="mx-auto flex w-full max-w-7xl shrink-0 items-center justify-between gap-6 px-4 py-3 sm:px-6">
        <Link to="/" className="font-display flex items-center gap-2 text-xl tracking-wider">
          <span className="bg-ember inline-block size-2.5 rounded-sm" aria-hidden="true" />
          {/* Special Elite는 대문자가 줄 상자 위쪽에 붙어 그려져 메뉴·점보다 3px 떠 보인다. */}
          <span className="relative top-[0.16em]">{site.name}</span>
        </Link>

        <ul className="text-fog hidden items-center gap-7 text-sm lg:flex">
          {navLinks.map((link) => (
            <li key={link.href}>
              <NavLink
                to={link.href}
                end={link.href === '/'}
                className={({ isActive }) =>
                  `border-b-2 py-3 transition ${isActive ? 'border-ember-light text-bone' : 'hover:text-bone border-transparent'}`
                }
              >
                {link.label}
              </NavLink>
            </li>
          ))}
        </ul>

        <div className="hidden items-center gap-2 lg:flex">
          <Link
            to="/download"
            className={buttonClass('secondary', 'px-5 py-2 text-sm backdrop-blur-none')}
          >
            다운로드
          </Link>
          <GameStartButton className="[&_button]:px-5 [&_button]:py-2 [&_button]:text-sm [&_p]:hidden" />
        </div>

        <button
          type="button"
          className="border-line rounded border p-2 lg:hidden"
          aria-expanded={open}
          aria-label="메뉴"
          onClick={() => setOpen((value) => !value)}
        >
          <svg
            className="size-5"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
          >
            {open ? <path d="M6 6l12 12M18 6 6 18" /> : <path d="M4 7h16M4 12h16M4 17h16" />}
          </svg>
        </button>
      </nav>

      {open && (
        <div className="bg-surface min-h-0 overflow-y-auto overscroll-contain border-t border-white/5 px-4 py-3 lg:hidden">
          <ul>
            {navLinks.map((link) => (
              <li key={link.href}>
                <NavLink
                  to={link.href}
                  end={link.href === '/'}
                  className={({ isActive }) =>
                    `block py-2 ${isActive ? 'text-ember-light' : 'hover:text-ember-light'}`
                  }
                  onClick={() => setOpen(false)}
                >
                  {link.label}
                </NavLink>
              </li>
            ))}
          </ul>
          <Link
            to="/download"
            className="hover:text-ember-light block py-2"
            onClick={() => setOpen(false)}
          >
            다운로드
          </Link>
          <GameStartButton className="mt-3" />
        </div>
      )}
    </header>
  );
}
