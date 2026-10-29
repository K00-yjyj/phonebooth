import { useState } from 'react';
import { site } from '../content';

const links = [
  { href: '#features', label: '특징' },
  { href: '#how-to-play', label: '플레이' },
  { href: '#download', label: '다운로드' },
];

export function Nav() {
  const [open, setOpen] = useState(false);

  return (
    <header className="border-line/60 bg-ink/80 sticky top-0 z-20 border-b backdrop-blur">
      <nav className="mx-auto flex max-w-6xl items-center justify-between px-4 py-3 sm:px-6">
        <a href="#top" className="flex items-center gap-2 font-semibold tracking-wide">
          <span className="bg-ember inline-block size-2.5 rounded-sm" aria-hidden="true" />
          {site.name}
        </a>

        <ul className="text-fog hidden items-center gap-8 text-sm md:flex">
          {links.map((link) => (
            <li key={link.href}>
              <a href={link.href} className="hover:text-bone transition">
                {link.label}
              </a>
            </li>
          ))}
        </ul>

        <a
          href="#download"
          className="bg-ember hover:bg-ember-light hidden rounded px-4 py-2 text-sm font-semibold transition md:inline-block"
        >
          다운로드
        </a>

        <button
          type="button"
          className="border-line rounded border p-2 md:hidden"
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
        <ul className="border-line/60 bg-surface border-t px-4 py-3 md:hidden">
          {links.map((link) => (
            <li key={link.href}>
              <a
                href={link.href}
                className="hover:text-ember-light block py-2"
                onClick={() => setOpen(false)}
              >
                {link.label}
              </a>
            </li>
          ))}
        </ul>
      )}
    </header>
  );
}
