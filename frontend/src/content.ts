// 페이지 문구. 게임 규칙은 docs/design/game-design.md를 따른다.
// 이미지는 docs/development/images 의 실제 플레이 화면을 WebP로 변환한 것이다(public/media/).
// media 는 갤러리의 공식 스크린샷이다.
import type { IconName } from './components/Icon';

export const site = {
  name: 'PHONE BOOTH',
  tagline: '괴물을 피해 공장을 수리하고 탈출하세요.',
  description:
    'PHONE BOOTH는 폐쇄된 공장에서 수리 작업을 맡은 1~4명의 플레이어가 괴물을 피해 탈출하는 협동 공포 게임입니다. 공장 곳곳의 고장 난 설비를 고치고, 수리 목표를 채워 엘리베이터를 타고 나가야 합니다.',
  facts: [
    { label: '인원', value: '1~4인 협동' },
    { label: '플랫폼', value: 'Windows PC' },
    { label: '한 판', value: '약 20~30분' },
  ],
  // 설치된 게임을 사이트에서 바로 실행하는 URL 스킴. 게임 설치기가 Windows에 등록한다.
  launchScheme: 'phonebooth://play',
} as const;

export const navLinks = [
  { href: '/', label: '메인' },
  { href: '/about', label: '게임소개' },
  { href: '/notices', label: '공지사항' },
  { href: '/board', label: '자유게시판' },
  { href: '/gallery', label: '갤러리' },
  { href: '/ranking', label: '랭킹' },
  { href: '/guide', label: '가이드' },
] as const;

// 배포 파일이 생기면 downloadUrl 에 주소를 넣는다. null 이면 "준비 중"으로 표시한다.
export const release: { version: string | null; downloadUrl: string | null } = {
  version: null,
  downloadUrl: null,
};

export const pillars: { title: string; body: string; icon: IconName }[] = [
  {
    title: '흩어진 수리 장치',
    body: '고장 난 설비는 여러 방과 층에 흩어져 있습니다. 팀원들과 역할을 나누면 여러 곳의 수리를 동시에 진행할 수 있습니다.',
    icon: 'split',
  },
  {
    title: '전화부스 통화',
    body: '멀리 있는 팀원과는 전화부스로 통화합니다. 서로 다른 곳에서 찾은 비밀번호나 장치 정보를 주고받으며 수리를 진행하세요.',
    icon: 'phone',
  },
  {
    title: '소리를 쫓는 괴물',
    body: '괴물은 전화벨과 통화 소리, 기계가 작동하는 소리를 듣고 다가옵니다. 작업 중에도 주변을 살피고, 위험할 때는 자리를 피해야 합니다.',
    icon: 'bolt',
  },
  {
    title: '알 수 없는 팀원 상태',
    body: '팀원의 위치나 생존 여부는 화면에 표시되지 않습니다. 직접 만나거나 전화로 연락해 상황을 확인해야 합니다.',
    icon: 'eye',
  },
];

export const media = [
  { src: '/media/flashlight-door.webp', alt: '손전등으로 전화부스 문을 비추는 1인칭 화면' },
  { src: '/media/booth.webp', alt: '어둠 속에 불 켜진 전화부스' },
  { src: '/media/phone-map.webp', alt: '전화기 화면의 탐사 지도' },
  { src: '/media/keypad.webp', alt: '보안 코드 키패드' },
  { src: '/media/generator.webp', alt: '부품을 끼워 수리하는 발전기' },
  { src: '/media/phone-ringing.webp', alt: '벨이 울리는 전화기와 경고등' },
  { src: '/media/exploration-map.webp', alt: '층별 탐사 지도 전체 화면' },
  { src: '/media/lobby-contract.webp', alt: '로비의 작업 계약서와 참가자 목록' },
] as const;

export const steps = [
  {
    title: '흩어진다',
    body: '참가 코드로 모인 팀이 공장에 투입됩니다. 지도도, 팀원 위치 표시도 없습니다.',
  },
  {
    title: '전화부스로 연결한다',
    body: '발견한 정보는 전화부스에서만 전할 수 있습니다. 벨 소리는 괴물도 듣습니다.',
  },
  {
    title: '수리하고 탈출한다',
    body: '임무를 마치면 시작 엘리베이터가 열립니다. 살아서 탑승한 사람만 나갑니다.',
  },
] as const;

// 게임 기본 키(Assets/_Project/Scripts/UI/GameSettingsData.cs, Settings/Resources/ControlActions). 게임에서 바꾸면 여기도 맞춘다.
export const controls: { group: string; items: { keys: string[]; action: string }[] }[] = [
  {
    group: '이동',
    items: [
      { keys: ['W', 'A', 'S', 'D'], action: '이동' },
      { keys: ['마우스'], action: '시점 돌리기' },
      { keys: ['L SHIFT'], action: '달리기' },
      { keys: ['L CTRL'], action: '웅크리기 (설정에서 누르고 있기/전환 선택)' },
    ],
  },
  {
    group: '조사·도구',
    items: [
      { keys: ['E'], action: '상호작용 (문·장치·전화부스) · 캔 마시기' },
      { keys: ['1', '2', '3', '4'], action: '들고 있는 칸 바꾸기' },
      { keys: ['F'], action: '손전등 켜기·끄기' },
      { keys: ['R'], action: '손전등 배터리 갈기' },
      { keys: ['TAB'], action: 'PDA 지도 열기·닫기 (휠로 확대)' },
    ],
  },
  {
    group: '그 밖에',
    items: [
      { keys: ['T'], action: '감정 표현 휠' },
      { keys: ['ESC'], action: '일시정지·설정' },
      { keys: ['A', 'D'], action: '관전 중 이전·다음 사람' },
      { keys: ['F'], action: '관전 중 길게 눌러 괴물 시점' },
    ],
  },
];

export const requirements = [
  { label: '운영체제', value: 'Windows 10 / 11 (64비트)' },
  { label: '네트워크', value: '인터넷 연결 (온라인 협동, 참가 코드로 입장)' },
  { label: '음성', value: '마이크 권장 (전화부스 음성 대화)' },
  { label: '실행', value: '설치 후 사이트의 게임 시작 버튼 또는 바탕화면 아이콘' },
] as const;

export const faq = [
  {
    q: '혼자서도 할 수 있나요?',
    a: '네. 1인 플레이에서는 협동 전용 미션이 빠집니다. 밸런스 기준은 4인입니다.',
  },
  {
    q: '마이크가 꼭 필요한가요?',
    a: '없어도 플레이할 수 있지만, 전화부스 음성 대화가 핵심이라 마이크를 권장합니다.',
  },
  {
    q: '괴물을 물리칠 수 있나요?',
    a: '없습니다. 전투·처치·시간 제한이 없고, 숨고 피하며 임무를 끝내는 게임입니다.',
  },
  {
    q: '친구와는 어떻게 같이 하나요?',
    a: '방장이 만든 참가 코드를 입력하면 같은 공장에 들어갑니다. 별도 서버 설정은 없습니다.',
  },
] as const;
