import { site } from '../content';

export function Footer() {
  return (
    <footer className="border-line/60 border-t">
      <div className="text-fog mx-auto flex max-w-6xl flex-col gap-2 px-4 py-8 text-sm sm:flex-row sm:items-center sm:justify-between sm:px-6">
        <p className="text-bone font-semibold">{site.name}</p>
        <p>SSAFY 15기 자율 프로젝트 S15P31E107</p>
      </div>
    </footer>
  );
}
