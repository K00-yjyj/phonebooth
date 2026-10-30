import { Ranking } from '../components/Ranking';
import { Page } from '../components/ui/Page';

export function Rankings() {
  return (
    <Page title="랭킹" lead="살아서 엘리베이터에 탑승한 횟수를 기준으로 순위를 집계합니다.">
      <Ranking />
    </Page>
  );
}
