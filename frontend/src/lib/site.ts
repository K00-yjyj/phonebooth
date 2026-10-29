import { api } from './api';

export const noticeTypes = [
  { value: 'notice', label: '공지사항' },
  { value: 'update', label: '업데이트' },
  { value: 'event', label: '이벤트' },
] as const;

export type NoticeType = (typeof noticeTypes)[number]['value'];
export type Notice = { id: number; type: NoticeType; title: string; publishedAt: string };
export type NoticeDetail = Notice & { content: string };
export type RankingRow = {
  rank: number;
  playerId: string;
  nickname: string;
  escapes: number;
  matches: number;
};
export type PageResult<T> = {
  items: T[];
  page: number;
  size: number;
  totalElements: number;
  totalPages: number;
};
export type HomeSummary = { notices: Notice[]; rankings: RankingRow[] };

export const siteApi = {
  home: () => api.get<HomeSummary>('/home'),
  notices: (page: number, type?: NoticeType) =>
    api.get<PageResult<Notice>>(`/notices?page=${page}&size=10${type ? `&type=${type}` : ''}`),
  notice: (id: string) => api.get<NoticeDetail>(`/notices/${encodeURIComponent(id)}`),
  rankings: (page: number) => api.get<PageResult<RankingRow>>(`/rankings?page=${page}&size=20`),
};

export function pageIndex(params: URLSearchParams) {
  const value = Number(params.get('page') ?? '1');
  return Number.isInteger(value) && value >= 1 && value <= 2147483647 ? value - 1 : 0;
}

export function noticeLabel(type: NoticeType) {
  return noticeTypes.find((item) => item.value === type)?.label ?? '공지사항';
}

export function formatDate(value: string) {
  return new Date(value).toLocaleDateString('ko-KR', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    timeZone: 'Asia/Seoul',
  });
}
