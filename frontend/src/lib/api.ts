// 백엔드 호출 공통 함수. 모든 요청은 같은 도메인의 /api/ 로 가고(Nginx가 backend:8080으로 넘김),
// 로그인 토큰이 있으면 Authorization 헤더를 붙인다. 새 API는 여기 함수로만 호출한다.
import { readToken } from './authStorage';

export const API_BASE = '/api';
export const SESSION_EXPIRED = 'phonebooth:session-expired';

export class ApiError extends Error {
  readonly status: number;

  constructor(status: number, message: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }

  // 상세 페이지에서 "찾을 수 없음"으로 보여 줄 오류. 없는 글(404)과 숫자가 아닌 id 같은 잘못된 주소(400) 둘 다다.
  get isMissing() {
    return this.status === 404 || this.status === 400;
  }

  // 백엔드에 아직 없는 기능(404)과 서버 다운(네트워크 오류)을 화면에서 구분해 보여 준다.
  get isNotImplemented() {
    return this.status === 404;
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set('Accept', 'application/json');
  // FormData는 브라우저가 multipart 경계를 포함한 Content-Type을 직접 붙인다.
  if (init.body !== undefined && !(init.body instanceof FormData)) {
    headers.set('Content-Type', 'application/json');
  }
  const token = readToken();
  if (token) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  let response: Response;
  try {
    response = await fetch(`${API_BASE}${path}`, { ...init, headers });
  } catch {
    throw new ApiError(0, '서버에 연결할 수 없습니다. 잠시 후 다시 시도해 주세요.');
  }

  if (!response.ok) {
    // 보낸 토큰이 만료·폐기됐으면(401) 로그인 표시를 지운다. AuthProvider가 이 이벤트를 듣는다.
    if (response.status === 401 && token) {
      window.dispatchEvent(new Event(SESSION_EXPIRED));
    }
    throw new ApiError(response.status, await readErrorMessage(response));
  }
  if (response.status === 204) {
    return undefined as T;
  }
  return (await response.json()) as T;
}

async function readErrorMessage(response: Response) {
  if (response.status === 413) {
    return '올린 파일이 너무 큽니다. 이미지는 5MB 이하만 올릴 수 있습니다.';
  }
  try {
    const body = (await response.json()) as { message?: string; detail?: string; error?: string };
    return body.message ?? body.detail ?? body.error ?? `요청 실패 (${response.status})`;
  } catch {
    // Nginx 요청 제한(429)은 JSON이 아닌 기본 페이지를 돌려준다.
    if (response.status === 429) {
      return '요청이 너무 잦습니다. 잠시 후 다시 시도해 주세요.';
    }
    return `요청 실패 (${response.status})`;
  }
}

export const api = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body: unknown) =>
    request<T>(path, { method: 'POST', body: JSON.stringify(body) }),
  put: <T>(path: string, body: unknown) =>
    request<T>(path, { method: 'PUT', body: JSON.stringify(body) }),
  // 파일이 있는 폼(이미지 업로드)은 FormData 그대로 보낸다.
  postForm: <T>(path: string, form: FormData) => request<T>(path, { method: 'POST', body: form }),
  putForm: <T>(path: string, form: FormData) => request<T>(path, { method: 'PUT', body: form }),
  delete: <T = void>(path: string) => request<T>(path, { method: 'DELETE' }),
};
