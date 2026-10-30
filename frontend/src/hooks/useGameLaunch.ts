import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { site } from '../content';

// "게임 시작" 공통 동작: 설치된 게임을 URL 스킴으로 실행한다.
// 1.5초 안에 브라우저가 백그라운드로 가지 않으면 다운로드 페이지로 안내한다.
// 설치돼 있으면 브라우저가 "앱 열기" 확인 창을 띄우는데, 이때는 페이지가 숨지 않고 포커스만 잃으므로 blur도 실행으로 본다.
export function useGameLaunch() {
  const navigate = useNavigate();
  const [notice, setNotice] = useState<string | null>(null);
  const timer = useRef<number | null>(null);

  useEffect(() => () => window.clearTimeout(timer.current ?? undefined), []);

  const start = () => {
    setNotice(null);
    const launchedAt = Date.now();
    const onLeave = () => window.clearTimeout(timer.current ?? undefined);
    document.addEventListener('visibilitychange', onLeave, { once: true });
    window.addEventListener('blur', onLeave, { once: true });

    window.location.href = site.launchScheme;
    timer.current = window.setTimeout(() => {
      document.removeEventListener('visibilitychange', onLeave);
      window.removeEventListener('blur', onLeave);
      if (!document.hidden && Date.now() - launchedAt < 3000) {
        setNotice('게임이 실행되지 않으면 다운로드 페이지에서 설치 파일을 확인해 주세요.');
        navigate('/download');
      }
    }, 1500);
  };

  return { start, notice };
}
