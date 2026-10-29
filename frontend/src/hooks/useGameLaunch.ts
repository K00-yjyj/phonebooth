import { useEffect, useRef, useState } from 'react';
import { site } from '../content';

// "게임 시작" 공통 동작: 설치된 게임을 URL 스킴으로 실행한다.
// 1.5초 안에 브라우저가 백그라운드로 가지 않으면(게임이 안 떴으면) 다운로드 구역으로 안내한다.
export function useGameLaunch() {
  const [notice, setNotice] = useState<string | null>(null);
  const timer = useRef<number | null>(null);

  useEffect(() => () => window.clearTimeout(timer.current ?? undefined), []);

  const start = () => {
    setNotice(null);
    const launchedAt = Date.now();
    const onHide = () => window.clearTimeout(timer.current ?? undefined);
    document.addEventListener('visibilitychange', onHide, { once: true });

    window.location.href = site.launchScheme;
    timer.current = window.setTimeout(() => {
      document.removeEventListener('visibilitychange', onHide);
      if (!document.hidden && Date.now() - launchedAt < 3000) {
        setNotice('게임이 설치되어 있지 않은 것 같습니다. 아래에서 설치 파일을 받아 주세요.');
        document.getElementById('download')?.scrollIntoView({ behavior: 'smooth' });
      }
    }, 1500);
  };

  return { start, notice };
}
