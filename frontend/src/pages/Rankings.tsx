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
          : '더 높은 단계까지 오른 순서로 매기고, 단계가 같으면 엘리베이터로 살아서 탈출한 횟수가 많은 순서로 매깁니다.'
      }
    >
      {/* 공지사항·갤러리와 같은 밑줄 탭. */}
      <div className="mx-auto mb-6 max-w-7xl px-4 sm:px-6">
        <nav aria-label="랭킹 보기" className="flex border-b border-white/10">
          {tabs.map((item) => (
            <Link
              key={item.value}
              to={item.value === 'games' ? '/ranking?tab=games' : '/ranking'}
              aria-current={tab === item.value ? 'page' : undefined}
              className={`-mb-px border-b-2 px-3 py-3 text-sm sm:px-5 ${tab === item.value ? 'border-ember text-bone font-semibold' : 'text-fog hover:text-bone border-transparent'}`}
            >
              {item.label}
            </Link>
          ))}
        </nav>
      </div>
      {tab === 'games' ? <GameHistory /> : <Ranking />}
    </Page>
  );
}
