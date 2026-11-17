import { useEffect } from 'react';
import { Navigate, Route, Routes, matchPath, useLocation, useNavigate } from 'react-router-dom';
import { Footer } from './components/Footer';
import { Nav } from './components/Nav';
import { Home } from './pages/Home';
import { Login } from './pages/Login';
import { Signup } from './pages/Signup';
import { GameInfo } from './pages/GameInfo';
import { Notices } from './pages/Notices';
import { NoticeDetail } from './pages/NoticeDetail';
import { Rankings } from './pages/Rankings';
import { MatchDetail } from './pages/MatchDetail';
import { PlayerProfile } from './pages/PlayerProfile';
import { Guide } from './pages/Guide';
import { DownloadPage } from './pages/DownloadPage';
import { NotFound } from './pages/NotFound';
import { NoticeWrite } from './pages/NoticeWrite';
import { Board } from './pages/Board';
import { BoardPost } from './pages/BoardPost';
import { BoardWrite } from './pages/BoardWrite';
import { Gallery } from './pages/Gallery';
import { navLinks, site } from './content';

const legacyPaths: Record<string, string> = {
  '#about': '/about',
  '#notices': '/notices',
  '#ranking': '/ranking',
  '#media': '/gallery',
  '#guide': '/guide',
  '#download': '/download',
  '#faq': '/guide#faq',
};

const pageTitles = [
  ['/notices/*', '공지사항'],
  ['/board/*', '자유게시판'],
  ['/gallery/*', '갤러리'],
  ['/matches/:id', '전적 상세'],
  ['/players/:id', '개인 전적'],
  ['/download', '다운로드'],
  ['/login', '로그인'],
  ['/signup', '회원가입'],
] as const;

function RouteEffects() {
  const { pathname, search, hash } = useLocation();
  const navigate = useNavigate();

  useEffect(() => {
    if (pathname === '/' && legacyPaths[hash]) {
      navigate(legacyPaths[hash], { replace: true });
      return;
    }
    const title =
      navLinks.find((link) => link.href === pathname)?.label ??
      pageTitles.find(([pattern]) => matchPath(pattern, pathname))?.[1] ??
      '페이지 안내';
    document.title = `${title} | ${site.name}`;
    if (hash) {
      document.getElementById(hash.slice(1))?.scrollIntoView({ behavior: 'instant' });
    } else {
      window.scrollTo({ top: 0, behavior: 'instant' });
    }
  }, [pathname, search, hash, navigate]);
  return null;
}

function App() {
  return (
    <>
      <RouteEffects />
      <Nav />
      <Routes>
        <Route path="/" element={<Home />} />
        <Route path="/about" element={<GameInfo />} />
        <Route path="/notices" element={<Notices />} />
        <Route path="/notices/write" element={<NoticeWrite />} />
        <Route path="/notices/:id" element={<NoticeDetail />} />
        <Route path="/notices/:id/edit" element={<NoticeWrite />} />
        <Route path="/board" element={<Board />} />
        <Route path="/board/write" element={<BoardWrite />} />
        <Route path="/board/:id" element={<BoardPost />} />
        <Route path="/board/:id/edit" element={<BoardWrite />} />
        <Route path="/gallery" element={<Gallery />} />
        <Route path="/gallery/:id" element={<BoardPost />} />
        <Route path="/gallery/:id/edit" element={<BoardWrite />} />
        <Route path="/ranking" element={<Rankings />} />
        <Route path="/matches" element={<Navigate to="/ranking?tab=games" replace />} />
        <Route path="/matches/:id" element={<MatchDetail />} />
        <Route path="/players/:id" element={<PlayerProfile />} />
        {/* 미디어는 갤러리로 합쳤다. 예전 링크는 갤러리로 보낸다. */}
        <Route path="/media" element={<Navigate to="/gallery" replace />} />
        <Route path="/guide" element={<Guide />} />
        <Route path="/download" element={<DownloadPage />} />
        <Route path="/login" element={<Login />} />
        <Route path="/signup" element={<Signup />} />
        <Route path="*" element={<NotFound />} />
      </Routes>
      <Footer />
    </>
  );
}

export default App;
