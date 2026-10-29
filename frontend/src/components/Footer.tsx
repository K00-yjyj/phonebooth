import { site } from '../content';

export function Footer() {
  return (
    <footer className="border-t border-white/5">
      <div className="text-fog mx-auto flex max-w-7xl flex-col gap-3 px-4 py-10 text-sm sm:flex-row sm:items-center sm:justify-between sm:px-6">
        <p className="font-display text-bone text-lg tracking-wider">{site.name}</p>
        <p>SSAFY 15기 자율 프로젝트 S15P31E107 · Windows PC · 개발 중</p>
      </div>
    </footer>
  );
}
