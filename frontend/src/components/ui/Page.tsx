import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { site } from '../../content';

export function Page({
  title,
  lead,
  children,
}: {
  title: string;
  lead?: string;
  children: ReactNode;
}) {
  return (
    <main className="min-h-[75svh] pt-32 sm:pt-36">
      <header className="mx-auto max-w-7xl px-4 pb-10 sm:px-6 sm:pb-12">
        <nav aria-label="현재 위치" className="text-fog mb-6 flex gap-2 text-xs">
          <Link to="/" className="hover:text-bone">
            {site.name}
          </Link>
          <span aria-hidden="true">/</span>
          <span aria-current="page">{title}</span>
        </nav>
        <h1 className="text-3xl font-bold tracking-tight sm:text-4xl">{title}</h1>
        {lead && <p className="text-fog mt-4 max-w-2xl leading-relaxed">{lead}</p>}
      </header>
      {children}
    </main>
  );
}
