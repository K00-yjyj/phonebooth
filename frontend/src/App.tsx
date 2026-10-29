import { Download } from './components/Download';
import { Features } from './components/Features';
import { Footer } from './components/Footer';
import { Hero } from './components/Hero';
import { HowToPlay } from './components/HowToPlay';
import { Nav } from './components/Nav';

function App() {
  return (
    <>
      <Nav />
      <main>
        <Hero />
        <Features />
        <HowToPlay />
        <Download />
      </main>
      <Footer />
    </>
  );
}

export default App;
