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
export type NoticeInput = { type: NoticeType; title: string; content: string };
export type PostSummary = {
  id: number;
  title: string;
  authorNickname: string;
  commentCount: number;
  createdAt: string;
};
export type Comment = {
  id: number;
  content: string;
  authorId: string;
  authorNickname: string;
  createdAt: string;
};
export type PostDetail = Omit<PostSummary, 'commentCount'> & {
  content: string;
  authorId: string;
  updatedAt: string;
  comments: Comment[];
};
export type PostInput = { title: string; content: string };

export const siteApi = {
  home: () => api.get<HomeSummary>('/home'),
  notices: (page: number, type?: NoticeType) =>
    api.get<PageResult<Notice>>(`/notices?page=${page}&size=10${type ? `&type=${type}` : ''}`),
  notice: (id: string) => api.get<NoticeDetail>(`/notices/${encodeURIComponent(id)}`),
  rankings: (page: number) => api.get<PageResult<RankingRow>>(`/rankings?page=${page}&size=20`),
  // 공지 쓰기는 관리자만 된다. 서버가 403으로 막는다.
  createNotice: (input: NoticeInput) => api.post<NoticeDetail>('/notices', input),
  updateNotice: (id: string, input: NoticeInput) =>
    api.put<NoticeDetail>(`/notices/${encodeURIComponent(id)}`, input),
  deleteNotice: (id: string) => api.delete(`/notices/${encodeURIComponent(id)}`),
};

export const boardApi = {
  posts: (page: number) => api.get<PageResult<PostSummary>>(`/board/posts?page=${page}&size=20`),
  post: (id: string) => api.get<PostDetail>(`/board/posts/${encodeURIComponent(id)}`),
  createPost: (input: PostInput) => api.post<PostDetail>('/board/posts', input),
  updatePost: (id: string, input: PostInput) =>
    api.put<PostDetail>(`/board/posts/${encodeURIComponent(id)}`, input),
  deletePost: (id: string) => api.delete(`/board/posts/${encodeURIComponent(id)}`),
  createComment: (postId: string, content: string) =>
    api.post<Comment>(`/board/posts/${encodeURIComponent(postId)}/comments`, { content }),
  updateComment: (id: number, content: string) =>
    api.put<Comment>(`/board/comments/${id}`, { content }),
  deleteComment: (id: number) => api.delete(`/board/comments/${id}`),
};

export function pageIndex(params: URLSearchParams) {
  const value = Number(params.get('page') ?? '1');
  return Number.isInteger(value) && value >= 1 && value <= 2147483647 ? value - 1 : 0;
}

export function noticeLabel(type: NoticeType) {
  return noticeTypes.find((item) => item.value === type)?.label ?? '공지사항';
}

export function formatDateTime(value: string) {
  return new Date(value).toLocaleString('ko-KR', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    timeZone: 'Asia/Seoul',
  });
}

export function formatDate(value: string) {
  return new Date(value).toLocaleDateString('ko-KR', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    timeZone: 'Asia/Seoul',
  });
}
