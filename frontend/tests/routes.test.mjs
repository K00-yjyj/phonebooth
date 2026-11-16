import { after, test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync } from 'node:fs';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { MemoryRouter } from 'react-router-dom';
import { createServer } from 'vite';

const server = await createServer({
  server: { middlewareMode: true },
  appType: 'custom',
  cacheDir: 'node_modules/.vite-tests',
});
after(() => server.close());
const { default: App } = await server.ssrLoadModule('/src/App.tsx');
const { AuthProvider } = await server.ssrLoadModule('/src/lib/auth.tsx');
const { Pagination } = await server.ssrLoadModule('/src/components/ui/Pagination.tsx');
const { NoticeList } = await server.ssrLoadModule('/src/components/NoticeList.tsx');
const { pageIndex, splitContent } = await server.ssrLoadModule('/src/lib/site.ts');
const { compareVersions, latestRelease } = await server.ssrLoadModule('/src/lib/release.ts');

function render(path, component = createElement(App)) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [path] },
      createElement(AuthProvider, null, component),
    ),
  );
}

for (const [path, heading] of [
  ['/', 'PHONE BOOTH'],
  ['/about', '게임소개'],
  ['/notices', '공지사항'],
  ['/notices/1', '공지사항'],
  ['/notices/write', '공지 작성'],
  ['/board', '자유게시판'],
  ['/board/1', '자유게시판'],
  ['/gallery/1', '갤러리'],
  ['/gallery', '갤러리'],
  ['/ranking', '랭킹'],
  ['/guide', '가이드'],
  ['/download', '다운로드'],
  ['/unknown-page', '페이지를 찾을 수 없습니다.'],
]) {
  test(`${path} renders its own page`, () => {
    const html = render(path);
    const headings = [...html.matchAll(/<h1\b[^>]*>(.*?)<\/h1>/g)];
    assert.equal(headings.length, 1);
    assert.equal(headings[0][1], heading);
    assert.doesNotMatch(html, /href="\/#/);
  });
}

test('비로그인은 게시판을 볼 수 있고 글쓰기·수정 주소는 안내 화면 없이 로그인으로 넘긴다', () => {
  assert.match(render('/board'), /href="\/board\/write"/);
  for (const path of ['/board/write', '/board/1/edit']) {
    const html = render(path);
    assert.doesNotMatch(html, /<h1\b/);
    assert.doesNotMatch(html, /로그인이 필요합니다/);
  }
});

test('home contains previews and links without the full detail sections', () => {
  const html = render('/');
  for (const path of ['/about', '/notices', '/ranking', '/gallery', '/guide', '/download']) {
    assert.ok(html.includes(`href="${path}"`));
  }
  assert.doesNotMatch(html, /id="(?:about|media|guide|download|faq)"/);
  assert.match(html, /공지사항/);
  assert.match(html, /탈출 랭킹/);
});

test('ranking navigation is active for the ranking page', () => {
  const links = render('/ranking').match(/<a\b[^>]*>/g);
  assert.ok(
    links.some((link) => link.includes('href="/ranking"') && link.includes('aria-current="page"')),
  );
});

test('pagination preserves the selected notice category', () => {
  const html = render(
    '/notices?type=update&page=2',
    createElement(Pagination, { page: 1, totalPages: 3 }),
  );
  assert.match(html, /href="\/notices\?type=update&amp;page=1"/);
  assert.match(html, /href="\/notices\?type=update&amp;page=3"/);
});

test('out of range pagination offers a direct return to the first page', () => {
  const html = render('/notices?page=99', createElement(Pagination, { page: 98, totalPages: 2 }));
  assert.match(html, /첫 페이지로/);
  assert.match(html, /href="\/notices\?page=1"/);
  assert.doesNotMatch(html, /99 \/ 2/);
});

test('notice links open details and titles are escaped', () => {
  const html = render(
    '/notices',
    createElement(NoticeList, {
      items: [
        {
          id: 42,
          type: 'notice',
          title: '<script>alert(1)</script>',
          publishedAt: '2026-01-01T12:00:00Z',
        },
      ],
    }),
  );
  assert.match(html, /href="\/notices\/42"/);
  assert.match(html, /&lt;script&gt;/);
  assert.doesNotMatch(html, /<script>/);
});

test('invalid URL page numbers fall back to the first page', () => {
  for (const value of ['-1', '0', 'abc', '1.5', 'Infinity', '2147483648']) {
    assert.equal(pageIndex(new URLSearchParams({ page: value })), 0);
  }
  assert.equal(pageIndex(new URLSearchParams({ page: '3' })), 2);
});

test('inline image lines become images only for uploaded board images', () => {
  const url = '/board/images/0f8fad5b-d9cb-469f-a165-70867728950e.png';
  assert.deepEqual(splitContent(`앞 문단\n![](${url})\n뒤 문단`), [
    { kind: 'text', text: '앞 문단' },
    { kind: 'image', url },
    { kind: 'text', text: '뒤 문단' },
  ]);
  assert.deepEqual(splitContent(`![](/api${url})`), [{ kind: 'image', url }]);
  // 외부 주소나 다른 경로는 이미지로 바꾸지 않고 글자 그대로 둔다.
  for (const line of ['![](https://evil.example/x.png)', '![](/board/images/../x.png)']) {
    assert.deepEqual(splitContent(line), [{ kind: 'text', text: line }]);
  }
});

test('gallery displays nine official screenshots with matching files', () => {
  const html = render('/gallery');
  assert.match(html, /공식 스크린샷 9장/);
  const images = [...html.matchAll(/<img\b[^>]* src="(\/media\/[^"]+\.webp)"/g)];
  assert.equal(images.length, 9);
  assert.equal(new Set(images.map(([, path]) => path)).size, 9);
  for (const [, path] of images) {
    assert.ok(existsSync(new URL(`../public${path}`, import.meta.url)), path);
  }
});

test('signup asks for the password twice', () => {
  const html = render('/signup');
  assert.match(html, /name="password"/);
  assert.match(html, /name="passwordConfirm"/);
  assert.match(html, /비밀번호 확인/);
});

test('설치본 목록에서 가장 높은 전체 패키지 버전을 고른다', () => {
  // 실제 vpk pack 결과 순서(새 버전이 앞, 차이 패키지 포함)
  const assets = [
    { Version: '1.0.2-beta.2', Type: 'Full', Size: 2 },
    { Version: '1.0.2-beta.2', Type: 'Delta', Size: 1 },
    { Version: '1.0.2-beta.1', Type: 'Full', Size: 3 },
  ];
  assert.deepEqual(latestRelease(assets), {
    version: '1.0.2-beta.2',
    downloadUrl: '/downloads/PhoneBooth-win-Setup.exe',
  });
  assert.deepEqual(latestRelease([...assets].reverse())?.version, '1.0.2-beta.2');
  assert.equal(latestRelease([]), null);
  assert.ok(compareVersions('1.0.2', '1.0.2-beta.2') > 0);
  assert.ok(compareVersions('1.0.2-beta.10', '1.0.2-beta.2') > 0);
  assert.ok(compareVersions('1.0.10', '1.0.9') > 0);
});

const { fetchLatestRelease } = await server.ssrLoadModule('/src/lib/release.ts');

test('다운로드 크기를 실제 설치 파일에서 읽는다', async (t) => {
  const fetch = t.mock.method(globalThis, 'fetch', async (url, options) => {
    if (url.endsWith('releases.win.json')) {
      return Response.json({ Assets: [{ Version: '2.0.4', Type: 'Full', Size: 10 }] });
    }
    assert.equal(url, '/downloads/PhoneBooth-win-Setup.exe');
    assert.equal(options.method, 'HEAD');
    return new Response(null, { headers: { 'Content-Length': '732843175' } });
  });
  assert.deepEqual(await fetchLatestRelease(), {
    version: '2.0.4',
    downloadUrl: '/downloads/PhoneBooth-win-Setup.exe',
    sizeBytes: 732843175,
  });
  assert.equal(fetch.mock.callCount(), 2);
});

test('릴리스 목록 없음과 서버 오류를 구분한다', async (t) => {
  let status = 404;
  t.mock.method(globalThis, 'fetch', async () => new Response(null, { status }));
  assert.equal(await fetchLatestRelease(), null);
  status = 503;
  await assert.rejects(fetchLatestRelease(), /배포 정보를 불러오지 못했습니다/);
});
