import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { site } from '../content';
import { api } from '../lib/api';
import { readToken } from '../lib/authStorage';

// "게임 시작" 공통 동작: 설치된 게임을 URL 스킴으로 실행한다.
// 로그인해 있으면 1회용 코드를 받아 `phonebooth://play?code=`로 넘기고, 게임이 그 코드로 같은 계정에 로그인한다.
// 로그인하지 않았거나 코드를 못 받으면 코드 없이 실행해 게임은 게스트로 시작한다.
// 1.5초 안에 브라우저가 백그라운드로 가지 않으면 다운로드 페이지로 안내한다.
// 설치돼 있으면 브라우저가 "앱 열기" 확인 창을 띄우는데, 이때는 페이지가 숨지 않고 포커스만 잃으므로 blur도 실행으로 본다.
export function useGameLaunch() {
  const navigate = useNavigate();
  const [notice, setNotice] = useState<string | null>(null);
  const timer = useRef<number | null>(null);

  useEffect(() => () => window.clearTimeout(timer.current ?? undefined), []);

  const launch = (url: string) => {
    const launchedAt = Date.now();
    const onLeave = () => window.clearTimeout(timer.current ?? undefined);
    document.addEventListener('visibilitychange', onLeave, { once: true });
    window.addEventListener('blur', onLeave, { once: true });

    window.location.href = url;
    timer.current = window.setTimeout(() => {
      document.removeEventListener('visibilitychange', onLeave);
      window.removeEventListener('blur', onLeave);
      if (!document.hidden && Date.now() - launchedAt < 3000) {
        setNotice('게임이 실행되지 않으면 다운로드 페이지에서 설치 파일을 확인해 주세요.');
        navigate('/download');
      }
    }, 1500);
  };

  const start = async () => {
    setNotice(null);
    if (!readToken()) {
      launch(site.launchScheme);
      return;
    }

    try {
      const { code } = await api.post<{ code: string }>('/auth/launch-code', {});
      launch(`${site.launchScheme}?code=${encodeURIComponent(code)}`);
    } catch {
      launch(site.launchScheme);
    }
  };

  return { start, notice };
}
