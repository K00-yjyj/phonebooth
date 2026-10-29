import { useGameLaunch } from '../hooks/useGameLaunch';
import { Button } from './ui/Button';

// 내비게이션·모바일 메뉴용 작은 게임 시작 버튼. 큰 버튼은 LaunchPanel.
export function GameStartButton({ className = '' }: { className?: string }) {
  const { start, notice } = useGameLaunch();

  return (
    <div className={className}>
      <Button onClick={start} className="w-full sm:w-auto">
        게임 시작
      </Button>
      {notice && (
        <p role="status" className="text-ember-light mt-2 text-sm">
          {notice}
        </p>
      )}
    </div>
  );
}
