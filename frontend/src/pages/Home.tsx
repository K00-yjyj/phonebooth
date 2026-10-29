import { About } from '../components/About';
import { Download } from '../components/Download';
import { Faq } from '../components/Faq';
import { Hero } from '../components/Hero';
import { HowToPlay } from '../components/HowToPlay';
import { Media } from '../components/Media';
import { NoticeBoard } from '../components/NoticeBoard';
import { Ranking } from '../components/Ranking';

export function Home() {
  return (
    <main>
      <Hero />
      <NoticeBoard />
      <About />
      <Media />
      <Ranking />
      <HowToPlay />
      <Download />
      <Faq />
    </main>
  );
}
