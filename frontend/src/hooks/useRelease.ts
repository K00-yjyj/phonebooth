import { fetchLatestRelease, type Release } from '../lib/release';
import { useApi } from './useApi';

// 동시에 열린 다운로드 버튼이 요청을 공유한다.
let pending: Promise<Release | null> | null = null;

function loadRelease() {
  pending ??= fetchLatestRelease().finally(() => {
    pending = null;
  });
  return pending;
}

export function useRelease() {
  return useApi(loadRelease);
}
