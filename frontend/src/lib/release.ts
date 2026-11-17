// 최신 게임 설치본 정보. Velopack이 만든 릴리스 목록(서버 downloads/releases.win.json)을 그대로 읽는다.
// 게임의 자동 업데이트도 같은 목록을 보므로 사이트와 게임이 항상 같은 버전을 가리킨다.
// 파일 이름은 vpk pack --packId PhoneBooth 결과다(docs/development/velopack.md).
const DOWNLOADS_BASE = '/downloads';
const SETUP_URL = `${DOWNLOADS_BASE}/PhoneBooth-win-Setup.exe`;

export type Release = { version: string; downloadUrl: string; sizeBytes: number | null };

type ReleaseAsset = { Version: string; Type: string };

export async function fetchLatestRelease(): Promise<Release | null> {
  const response = await fetch(`${DOWNLOADS_BASE}/releases.win.json`, { cache: 'no-cache' });
  if (response.status === 404) return null;
  if (!response.ok) throw new Error('배포 정보를 불러오지 못했습니다.');

  const feed = (await response.json()) as { Assets?: ReleaseAsset[] };
  const release = latestRelease(feed.Assets ?? []);
  if (!release) return null;

  // releases.win.json의 크기는 업데이트 패키지용이다. 버튼이 내려받는 설치 파일에서 크기를 읽는다.
  const installer = await fetch(release.downloadUrl, { method: 'HEAD', cache: 'no-cache' });
  if (!installer.ok) throw new Error('설치 파일을 확인하지 못했습니다.');
  const size = Number(installer.headers.get('Content-Length'));
  return { ...release, sizeBytes: Number.isSafeInteger(size) && size > 0 ? size : null };
}

// 목록 순서는 보장되지 않으므로 버전을 비교해 고른다. 차이 패키지(Delta)는 업데이트용이라 전체 패키지만 본다.
export function latestRelease(assets: ReleaseAsset[]): Omit<Release, 'sizeBytes'> | null {
  const latest = assets
    .filter((asset) => asset.Type === 'Full')
    .reduce<ReleaseAsset | null>(
      (best, asset) => (!best || compareVersions(asset.Version, best.Version) > 0 ? asset : best),
      null,
    );
  return latest ? { version: latest.Version, downloadUrl: SETUP_URL } : null;
}

// 1.0.2 > 1.0.2-beta.2 > 1.0.2-beta.1 (SemVer). 숫자는 크기로, 프리릴리스 꼬리는 숫자를 섞어 비교한다.
export function compareVersions(a: string, b: string): number {
  const [coreA, preA] = splitVersion(a);
  const [coreB, preB] = splitVersion(b);
  for (let i = 0; i < Math.max(coreA.length, coreB.length); i++) {
    const diff = (coreA[i] ?? 0) - (coreB[i] ?? 0);
    if (diff !== 0) {
      return diff;
    }
  }

  if (preA === preB) {
    return 0;
  }
  if (!preA || !preB) {
    return preA ? -1 : 1;
  }
  return preA.localeCompare(preB, undefined, { numeric: true });
}

function splitVersion(version: string): [number[], string] {
  const [core, ...pre] = version.split('-');
  return [core.split('.').map(Number), pre.join('-')];
}
