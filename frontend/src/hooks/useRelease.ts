import { useEffect, useState } from 'react';
import { fetchLatestRelease, type Release } from '../lib/release';

// 한 페이지에 다운로드 버튼이 여러 개라 목록은 한 번만 받아 나눠 쓴다.
let pending: Promise<Release | null> | null = null;

// 아직 받는 중이거나 서버에 설치본이 없으면 null이다. 버튼은 "준비 중"으로 보인다.
export function useRelease(): Release | null {
  const [release, setRelease] = useState<Release | null>(null);

  useEffect(() => {
    let cancelled = false;
    pending ??= fetchLatestRelease().catch(() => null);
    pending.then((latest) => {
      if (!cancelled) {
        setRelease(latest);
      }
    });
    return () => {
      cancelled = true;
    };
  }, []);

  return release;
}
