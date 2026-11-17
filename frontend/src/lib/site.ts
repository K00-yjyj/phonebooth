import { API_BASE, api } from './api';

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
  bestStage: number;
  escapes: number;
  matches: number;
  deaths: number;
  seconds: number;
};
// 랭킹 표 정렬(S15P31E107-468). 순위는 정렬과 무관하게 랭킹 기준이다.
export const rankingSorts = [
  'rank',
  'bestStage',
  'escapes',
  'escapeRate',
  'deaths',
  'matches',
  'seconds',
] as const;
export type RankingSort = (typeof rankingSorts)[number];
export type SortOrder = 'asc' | 'desc';
export type RankingOrdering = { sort: RankingSort; order: SortOrder };
export const defaultRankingOrdering: RankingOrdering = { sort: 'rank', order: 'asc' };

// URL의 sort·order를 읽는다. 모르는 값이면 기본(순위 오름차순).
export function rankingOrdering(params: URLSearchParams): RankingOrdering {
  const sort = params.get('sort');
  const order = params.get('order');
  if (!sort || !(rankingSorts as readonly string[]).includes(sort)) return defaultRankingOrdering;
  return {
    sort: sort as RankingSort,
    order: order === 'asc' ? 'asc' : order === 'desc' ? 'desc' : sort === 'rank' ? 'asc' : 'desc',
  };
}

export type PageResult<T> = {
  items: T[];
  page: number;
  size: number;
  totalElements: number;
  totalPages: number;
};
export type HomeSummary = { notices: Notice[]; rankings: RankingRow[] };

// 게임 단위 전적. 한 게임은 성공해서 다음 단계로 이어진 판들이다.
// hostNickname은 방장(방장 표시가 없는 옛 기록은 가장 먼저 결과를 보낸 사람).
// stage는 마지막(가장 높은) 단계, cleared는 그 단계에서 누군가 탈출했는지다.
export type MatchOutcome = 'escaped' | 'dead' | 'leftBehind';
export type GameSummary = {
  gameId: string;
  playedAt: string;
  hostNickname: string;
  players: number;
  stage: number | null;
  stages: number;
  cleared: boolean;
  escaped: number;
  seconds: number | null;
  version: string | null;
};
// 한 사람의 한 단계 기록. 1.0.7까지의 기록은 모두 null이다. distance는 m, 시간은 초.
// 칭호·부활·추격(S15P31E107-462)은 그 전 기록이면 null·빈 배열이다.
export type PlayerStats = {
  missionsDone: number | null;
  hits: number | null;
  survivalSeconds: number | null;
  distance: number | null;
  callSeconds: number | null;
  mimicked: number | null;
  chased: number | null;
  diedInCall: boolean | null;
  revived: number | null;
  revives: number | null;
  deaths: number | null;
  titles: string[];
};

// 단계 결과 칭호(게임 RoundTitleKind)의 한국어 이름. 모르는 종류는 이름을 그대로 보여 준다.
export const titleNames: Record<string, string> = {
  EmployeeOfTheMonth: '이달의 우수사원',
  SalaryThief: '월급 루팡',
  WalkingSandbag: '걸어 다니는 샌드백',
  MonstersFavorite: '최애의 아이',
  DiedInMeeting: '회의 중 사망',
  Marathoner: '마라토너',
  LastSurvivor: '최후의 생존자',
};
export function titleLabel(kind: string) {
  return titleNames[kind] ?? kind;
}
// playerId가 null이면 게스트다(개인 전적 없음).
export type MatchMember = {
  playerId: string | null;
  nickname: string;
  outcome: MatchOutcome;
  escaped: boolean;
  host: boolean;
  stats: PlayerStats | null;
};
export type StageRecord = {
  matchId: string;
  stage: number | null;
  playedAt: string;
  players: number;
  reported: number;
  escaped: number;
  success: boolean;
  seconds: number | null;
  missionsCompleted: number | null;
  missionsTarget: number | null;
  hostNickname: string;
  version: string | null;
  members: MatchMember[];
};
export type GameDetail = { game: GameSummary; stages: StageRecord[] };

// 개인 전적. rank는 랭킹과 같은 기준, longest는 가장 오래 걸린 단계 시간(초),
// stages[].fastest는 그 단계를 탈출한 판 중 가장 빨랐던 시간(초)이다.
export type PlayerProfile = {
  playerId: string;
  nickname: string;
  rank: number;
  bestStage: number;
  matches: number;
  escapes: number;
  deaths: number;
  leftBehind: number;
  games: number;
  seconds: number;
  longest: number | null;
  firstPlayedAt: string | null;
  lastPlayedAt: string | null;
  // 합계. longestSurvival은 한 단계에서 가장 오래 산 시간(초). 값을 보낸 판이 없으면 null.
  totals: {
    missionsDone: number | null;
    hits: number | null;
    longestSurvival: number | null;
    distance: number | null;
    callSeconds: number | null;
    mimicked: number | null;
    chased: number | null;
    diedInCall: number | null;
    revived: number | null;
    revives: number | null;
  } | null;
  stages: { stage: number; plays: number; escapes: number; fastest: number | null }[];
  recentGames: { game: GameSummary; stage: number | null; outcome: MatchOutcome }[];
  teammates: { playerId: string; nickname: string | null; games: number }[];
  // 받은 칭호 종류와 횟수, 많이 받은 순.
  titles: { kind: string; count: number }[];
};
export type NoticeInput = { type: NoticeType; title: string; content: string };

// 갤러리 분류. 자유게시판 글은 category가 free다.
export const galleryTypes = [
  { value: 'screenshot', label: '스크린샷' },
  { value: 'fanart', label: '팬아트' },
] as const;
export type GalleryType = (typeof galleryTypes)[number]['value'];
export type PostCategory = 'free' | GalleryType;
export type PostSummary = {
  id: number;
  category: PostCategory;
  title: string;
  // 갤러리는 짧은 설명(100자), 자유게시판은 본문.
  content: string;
  authorId: string;
  authorNickname: string;
  // 백엔드 기준 경로. 화면에서는 imageSrc()로 /api 를 붙인다. 이미지가 없으면 null.
  imageUrl: string | null;
  commentCount: number;
  likeCount: number;
  // 로그인한 내가 눌렀는지. 비로그인은 항상 false.
  liked: boolean;
  createdAt: string;
};
export type LikeStatus = Pick<PostSummary, 'likeCount' | 'liked'>;
export type Comment = {
  id: number;
  content: string;
  authorId: string;
  authorNickname: string;
  likeCount: number;
  liked: boolean;
  createdAt: string;
};
export type PostDetail = Omit<PostSummary, 'commentCount'> & {
  updatedAt: string;
  comments: Comment[];
};

export const siteApi = {
  home: () => api.get<HomeSummary>('/home'),
  notices: (page: number, type?: NoticeType) =>
    api.get<PageResult<Notice>>(`/notices?page=${page}&size=10${type ? `&type=${type}` : ''}`),
  notice: (id: string) => api.get<NoticeDetail>(`/notices/${encodeURIComponent(id)}`),
  rankings: (page: number, ordering: RankingOrdering = defaultRankingOrdering) =>
    api.get<PageResult<RankingRow>>(
      `/rankings?page=${page}&size=20&sort=${ordering.sort}&order=${ordering.order}`,
    ),
  games: (page: number) => api.get<PageResult<GameSummary>>(`/matches?page=${page}&size=20`),
  game: (id: string) => api.get<GameDetail>(`/matches/${encodeURIComponent(id)}`),
  player: (id: string) => api.get<PlayerProfile>(`/players/${encodeURIComponent(id)}`),
  // 공지 쓰기는 관리자만 된다. 서버가 403으로 막는다.
  createNotice: (input: NoticeInput) => api.post<NoticeDetail>('/notices', input),
  updateNotice: (id: string, input: NoticeInput) =>
    api.put<NoticeDetail>(`/notices/${encodeURIComponent(id)}`, input),
  deleteNotice: (id: string) => api.delete(`/notices/${encodeURIComponent(id)}`),
};

// 글 작성·수정은 multipart form(title, content, category, image, removeImage)이라 FormData로 보낸다.
// 목록 category의 gallery는 스크린샷·팬아트 전체다.
export const boardApi = {
  posts: (page: number, category: PostCategory | 'gallery' = 'free') =>
    api.get<PageResult<PostSummary>>(`/board/posts?category=${category}&page=${page}&size=20`),
  post: (id: string) => api.get<PostDetail>(`/board/posts/${encodeURIComponent(id)}`),
  createPost: (form: FormData) => api.postForm<PostDetail>('/board/posts', form),
  updatePost: (id: string, form: FormData) =>
    api.putForm<PostDetail>(`/board/posts/${encodeURIComponent(id)}`, form),
  deletePost: (id: string) => api.delete(`/board/posts/${encodeURIComponent(id)}`),
  createComment: (postId: string, content: string) =>
    api.post<Comment>(`/board/posts/${encodeURIComponent(postId)}/comments`, { content }),
  updateComment: (id: number, content: string) =>
    api.put<Comment>(`/board/comments/${id}`, { content }),
  deleteComment: (id: number) => api.delete(`/board/comments/${id}`),
  // 좋아요는 회원당 글·댓글마다 한 번. 이미 누른 상태로 다시 보내도 수는 그대로다.
  like: (postId: string) =>
    api.put<LikeStatus>(`/board/posts/${encodeURIComponent(postId)}/like`, {}),
  unlike: (postId: string) =>
    api.delete<LikeStatus>(`/board/posts/${encodeURIComponent(postId)}/like`),
  likeComment: (id: number) => api.put<LikeStatus>(`/board/comments/${id}/like`, {}),
  unlikeComment: (id: number) => api.delete<LikeStatus>(`/board/comments/${id}/like`),
  // 본문 중간 이미지. 응답 url을 inlineImageLine()으로 본문에 넣는다.
  uploadInlineImage: (file: File) => {
    const form = new FormData();
    form.append('image', file);
    return api.postForm<{ url: string }>('/board/images', form);
  },
};

// 본문에서 이 형식의 한 줄만 이미지로 바꿔 보여 준다. 서버가 준 /board/images/ 주소만 받는다.
const INLINE_IMAGE =
  /^!\[[^\]]*\]\((?:\/api)?(\/board\/images\/[0-9a-f-]+\.(?:jpg|png|webp|gif))\)$/;

// 한 글에 넣을 수 있는 본문 이미지 수. 서버(BoardController.INLINE_IMAGE_MAX)와 같게 둔다.
export const INLINE_IMAGE_MAX = 20;

export function inlineImageLine(url: string) {
  return `![](${url})`;
}

/** 이미지 줄이면 그 주소, 아니면 null. */
export function inlineImageUrl(line: string) {
  return INLINE_IMAGE.exec(line.trim())?.[1] ?? null;
}

export type ContentPart = { kind: 'text'; text: string } | { kind: 'image'; url: string };

// 본문을 글 덩어리와 이미지 줄로 나눈다. 이미지 줄이 아닌 것은 그대로 글이다.
export function splitContent(content: string): ContentPart[] {
  const parts: ContentPart[] = [];
  let text: string[] = [];
  const flush = () => {
    const joined = text.join('\n').replace(/^\n+|\n+$/g, '');
    if (joined) parts.push({ kind: 'text', text: joined });
    text = [];
  };
  for (const line of content.split('\n')) {
    const match = INLINE_IMAGE.exec(line.trim());
    if (match) {
      flush();
      parts.push({ kind: 'image', url: match[1] });
    } else {
      text.push(line);
    }
  }
  flush();
  return parts;
}

export function firstInlineImage(content: string) {
  const part = splitContent(content).find((item) => item.kind === 'image');
  return part?.kind === 'image' ? part.url : null;
}

export function imageSrc(imageUrl: string) {
  return `${API_BASE}${imageUrl}`;
}

// 갤러리 글(스크린샷·팬아트)은 /gallery/:id, 자유게시판 글은 /board/:id. 목록·제목·삭제 후 이동이 각자 게시판으로 간다.
export function postBase(category: PostCategory) {
  return category === 'free' ? '/board' : '/gallery';
}

export function galleryLabel(category: PostCategory) {
  return galleryTypes.find((item) => item.value === category)?.label ?? '자유게시판';
}

export function pageIndex(params: URLSearchParams) {
  const value = Number(params.get('page') ?? '1');
  return Number.isInteger(value) && value >= 1 && value <= 2147483647 ? value - 1 : 0;
}

export function noticeLabel(type: NoticeType) {
  return noticeTypes.find((item) => item.value === type)?.label ?? '공지사항';
}

// 날짜·시간 안에서는 줄이 바뀌지 않게 칸을 줄바꿈 없는 공백(NBSP)으로 잇는다. 좁으면 날짜와 시간 사이에서만 바뀐다.
const keepTogether = (text: string) => text.replace(/ /g, ' ');

export function formatDateTime(value: string) {
  const date = new Date(value);
  const day = date.toLocaleDateString('ko-KR', {
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    timeZone: 'Asia/Seoul',
  });
  const time = date.toLocaleTimeString('ko-KR', {
    hour: '2-digit',
    minute: '2-digit',
    timeZone: 'Asia/Seoul',
  });
  return `${keepTogether(day)} ${keepTogether(time)}`;
}

export const outcomeLabels: Record<MatchOutcome, string> = {
  escaped: '탈출',
  dead: '사망',
  leftBehind: '낙오',
};

// 전적 결과 표기. "2단계 실패", 단계 정보가 없으면 "실패".
// 게임 요약 한 줄. 단계에 끝이 없어 모든 게임이 결국 전멸로 끝나므로 성공·실패 대신 도달 단계를 보여 준다.
export function stageReached(stage: number | null) {
  return stage === null ? '-' : `${stage}단계 도달`;
}

// 탈출률(%). 판이 없으면 대시.
export function escapeRate(escapes: number, plays: number) {
  return plays > 0 ? `${Math.round((escapes / plays) * 100)}%` : '-';
}

// 판 길이(초)를 "7분 12초"로. 기록이 없으면 대시.
export function formatDuration(seconds: number | null) {
  if (seconds === null) return '-';
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.floor((seconds % 3600) / 60);
  if (hours > 0) return `${hours}시간 ${minutes}분`;
  return minutes > 0 ? `${minutes}분 ${seconds % 60}초` : `${seconds}초`;
}

// 플레이한 게임 버전을 "v1.0.9"로. 버전을 보내지 않은 옛 기록은 null이라 빈 문자열.
export function formatVersion(version: string | null) {
  return version === null ? '' : `v${version}`;
}

// 걸은 거리(m)를 "420 m" 또는 "1.2 km"로. 기록이 없으면 대시.
export function formatDistance(meters: number | null) {
  if (meters === null) return '-';
  return meters >= 1000 ? `${(meters / 1000).toFixed(1)} km` : `${meters} m`;
}

// 팀원 한 줄에 붙이는 개인 기록. 기록이 없는 예전 판은 빈 문자열.
export function formatPlayerStats(stats: PlayerStats | null) {
  if (stats === null || stats.missionsDone === null) return '';
  return [
    `미션 ${stats.missionsDone}`,
    `피격 ${stats.hits ?? 0}`,
    `생존 ${formatDuration(stats.survivalSeconds)}`,
    formatDistance(stats.distance),
    `통화 ${formatDuration(stats.callSeconds)}`,
    stats.chased !== null && `추격 ${stats.chased}`,
    stats.revived !== null && stats.revived > 0 && `부활 ${stats.revived}`,
    stats.revives !== null && stats.revives > 0 && `살림 ${stats.revives}`,
  ]
    .filter((part): part is string => typeof part === 'string')
    .join(' · ');
}

export function formatDate(value: string) {
  return keepTogether(
    new Date(value).toLocaleDateString('ko-KR', {
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
      timeZone: 'Asia/Seoul',
    }),
  );
}
