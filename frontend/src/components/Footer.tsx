import { site } from '../content';
import { Link } from 'react-router-dom';

export function Footer() {
  return (
    <footer className="border-t border-white/5">
      <div className="text-fog mx-auto flex max-w-7xl flex-col gap-3 px-4 py-10 text-sm sm:flex-row sm:items-center sm:justify-between sm:px-6">
        {/* Special Elite 대문자가 위로 떠 보여 오른쪽 링크와 가운데를 맞춘다. */}
        <p className="font-display text-bone relative top-[0.08em] text-lg tracking-wider">
          {site.name}
        </p>
        <nav aria-label="하단 메뉴" className="flex flex-wrap gap-4 text-xs">
          <Link to="/about" className="hover:text-bone">
            게임소개
          </Link>
          <Link to="/guide" className="hover:text-bone">
            가이드·FAQ
          </Link>
          <Link to="/download" className="hover:text-bone">
            다운로드
          </Link>
        </nav>
      </div>
    </footer>
  );
}
