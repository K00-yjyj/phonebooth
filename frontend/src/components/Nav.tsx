import { useState } from 'react';
import { navLinks, site } from '../content';
import { buttonClass } from './ui/buttonClass';

export function Nav() {
  const [open, setOpen] = useState(false);

  return (
    <header className="bg-ink/70 fixed inset-x-0 top-0 z-30 border-b border-white/5 backdrop-blur-md">
      <nav className="mx-auto flex max-w-7xl items-center justify-between px-4 py-3 sm:px-6">
        <a href="#top" className="font-display flex items-center gap-2 text-lg tracking-wider">
          <span className="bg-ember inline-block size-2.5 rounded-sm" aria-hidden="true" />
          {site.name}
        </a>

        <ul className="text-fog hidden items-center gap-8 text-sm md:flex">
          {navLinks.map((link) => (
            <li key={link.href}>
              <a href={link.href} className="hover:text-bone transition">
                {link.label}
              </a>
            </li>
          ))}
        </ul>

        <a
          href="#download"
          className={buttonClass('primary', 'hidden px-4 py-2 text-sm shadow-none md:inline-flex')}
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
        <ul className="bg-surface border-t border-white/5 px-4 py-3 md:hidden">
          {[...navLinks, { href: '#download', label: '다운로드' }].map((link) => (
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
