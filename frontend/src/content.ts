// 페이지 문구. 기획서(docs/design/game-design.md)의 핵심 경험과 네 기둥을 그대로 옮겼다.
// 이미지는 docs/development/images 의 실제 플레이 화면을 WebP로 변환한 것이다(public/media/).
import type { IconName } from './components/Icon';

export const site = {
  name: 'PHONE BOOTH',
  tagline: '서로 떨어져 있기 때문에 협력해야 하고, 협력하기 위해 위험한 장소를 찾아가야 합니다.',
  description:
    '폐쇄된 공장에 투입된 작업자들이 제한된 통신과 전화부스로 협력하고, 괴물을 피해 수리 임무를 마친 뒤 탈출하는 1~4인 협동 공포 탈출 게임입니다.',
  facts: [
    { label: '인원', value: '1~4인 협동' },
    { label: '플랫폼', value: 'Windows PC' },
    { label: '한 판', value: '약 20~30분' },
  ],
  // 설치된 게임을 사이트에서 바로 실행하는 URL 스킴. 게임 설치기가 Windows에 등록한다.
  launchScheme: 'phonebooth://play',
} as const;

export const navLinks = [
  { href: '/#about', label: '게임소개' },
  { href: '/#notices', label: '공지사항' },
  { href: '/#ranking', label: '랭킹' },
  { href: '/#media', label: '미디어' },
  { href: '/#guide', label: '가이드' },
  { href: '/#download', label: '다운로드' },
] as const;

// 배포 파일이 생기면 downloadUrl 에 주소를 넣는다. null 이면 "준비 중"으로 표시한다.
export const release: { version: string | null; downloadUrl: string | null } = {
  version: null,
  downloadUrl: null,
};

export const pillars: { title: string; body: string; icon: IconName }[] = [
  {
    title: '떨어져야 이긴다',
    body: '수리 임무는 공장 곳곳에 흩어져 있습니다. 빨리 끝내려면 팀은 갈라져야 합니다.',
    icon: 'split',
  },
  {
    title: '연결에는 대가가 따른다',
    body: '멀리 있는 팀원과 말할 유일한 방법은 전화부스. 소통은 위험한 장소에서만 가능합니다.',
    icon: 'phone',
  },
  {
    title: '유용한 것은 시끄럽다',
    body: '전화벨, 통화 소리, 편리한 장치일수록 괴물을 부릅니다.',
    icon: 'bolt',
  },
  {
    title: '모르는 것이 무섭다',
    body: '괴물과 팀원의 위치, 누가 죽었는지 알려 주지 않습니다. 침묵이 곧 공포입니다.',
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
