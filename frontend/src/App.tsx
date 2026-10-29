import { About } from './components/About';
import { Download } from './components/Download';
import { Faq } from './components/Faq';
import { Footer } from './components/Footer';
import { Hero } from './components/Hero';
import { HowToPlay } from './components/HowToPlay';
import { Media } from './components/Media';
import { Nav } from './components/Nav';

function App() {
  return (
    <>
      <Nav />
      <main>
        <Hero />
        <About />
        <Media />
        <HowToPlay />
        <Download />
        <Faq />
      </main>
      <Footer />
    </>
  );
}

export default App;
