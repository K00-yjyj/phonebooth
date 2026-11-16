import { useEffect, useRef } from 'react';
import { useNavigate } from 'react-router-dom';
import { site } from '../content';
import { api } from '../lib/api';
import { readToken } from '../lib/authStorage';

// "게임 시작" 공통 동작: 설치된 게임을 URL 스킴으로 실행한다.
// 로그인해 있으면 1회용 코드를 받아 `phonebooth://play?code=`로 넘기고, 게임이 그 코드로 같은 계정에 로그인한다.
// 로그인하지 않았거나 코드를 못 받으면 코드 없이 실행해 게임은 게스트로 시작한다.
// 1.5초 안에 브라우저가 백그라운드로 가지 않으면 다운로드 페이지로 안내한다.
// 설치돼 있으면 브라우저가 "앱 열기" 확인 창을 띄우는데, 이때는 페이지가 숨지 않고 포커스만 잃으므로 blur도 실행으로 본다.
// 실패 안내는 다운로드 페이지가 location.state.launchFailed를 보고 띄운다(이 버튼은 이동하면서 사라지므로).
export function useGameLaunch() {
  const navigate = useNavigate();
  // 실행 확인 중(1.5초)에 다시 누르면 코드를 또 받거나 먼저 건 타이머가 남아, 실행됐는데도
  // 다운로드로 보낼 수 있다. 확인이 끝날 때까지 다시 누름을 무시한다.
  const pending = useRef(false);
  const cleanup = useRef<(() => void) | null>(null);

  useEffect(() => () => cleanup.current?.(), []);

  const launch = (url: string) => {
    const launchedAt = Date.now();
    let timer = 0;
    const finish = () => {
      window.clearTimeout(timer);
      document.removeEventListener('visibilitychange', finish);
      window.removeEventListener('blur', finish);
      pending.current = false;
      cleanup.current = null;
    };
    cleanup.current = finish;
    document.addEventListener('visibilitychange', finish, { once: true });
    window.addEventListener('blur', finish, { once: true });

    window.location.href = url;
    timer = window.setTimeout(() => {
      const failed = !document.hidden && Date.now() - launchedAt < 3000;
      finish();
      if (failed) {
        navigate('/download', { state: { launchFailed: true } });
      }
    }, 1500);
  };

  const start = async () => {
    if (pending.current) return;
    pending.current = true;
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

  return { start };
}
