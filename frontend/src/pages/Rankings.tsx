import { Link, useSearchParams } from 'react-router-dom';
import { GameHistory } from '../components/GameHistory';
import { Ranking } from '../components/Ranking';
import { Page } from '../components/ui/Page';

const tabs = [
  { value: 'players', label: '개인 랭킹' },
  { value: 'games', label: '전적' },
] as const;

export function Rankings() {
  const [params] = useSearchParams();
  const tab = params.get('tab') === 'games' ? 'games' : 'players';

  return (
    <Page
      title="랭킹"
      lead={
        tab === 'games'
          ? '최근 게임부터 기록합니다. 성공해서 다음 단계로 이어진 판들은 한 게임으로 묶입니다.'
          : '최고 도달 단계가 높은 순, 같으면 살아서 엘리베이터에 탑승한 횟수 순으로 집계합니다.'
      }
    >
      <nav aria-label="랭킹 보기" className="mx-auto mb-6 flex max-w-7xl gap-2 px-4 sm:px-6">
        {tabs.map((item) => (
          <Link
            key={item.value}
            to={item.value === 'games' ? '/ranking?tab=games' : '/ranking'}
            aria-current={tab === item.value ? 'page' : undefined}
            className={`rounded-full border px-4 py-1.5 text-sm transition ${
              tab === item.value
                ? 'border-ember bg-ember/15 text-bone'
                : 'border-line text-fog hover:text-bone'
            }`}
          >
            <span className="nudge-r">{item.label}</span>
          </Link>
        ))}
      </nav>
      {tab === 'games' ? <GameHistory /> : <Ranking />}
    </Page>
  );
}
