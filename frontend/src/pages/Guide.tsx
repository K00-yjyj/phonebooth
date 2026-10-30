import { Controls } from '../components/Controls';
import { Faq } from '../components/Faq';
import { HowToPlay } from '../components/HowToPlay';
import { Page } from '../components/ui/Page';

export function Guide() {
  return (
    <Page title="플레이 가이드">
      <HowToPlay />
      <Controls />
      <Faq />
    </Page>
  );
}
