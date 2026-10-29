// 페이지 문구. 기획서(docs/design/game-design.md)의 핵심 경험과 네 기둥을 그대로 옮겼다.
export const site = {
  name: 'Factory Escape',
  tagline: '서로 떨어져 있기 때문에 협력해야 하고, 협력하기 위해 위험한 장소를 찾아가야 합니다.',
  description:
    '폐쇄된 공장에 투입된 작업자들이 제한된 통신과 전화부스로 협력하고, 괴물을 피해 수리 임무를 마친 뒤 탈출하는 1~4인 협동 공포 탈출 게임입니다.',
  facts: [
    { label: '인원', value: '1~4인 협동' },
    { label: '플랫폼', value: 'Windows PC' },
    { label: '한 판', value: '약 20~30분' },
  ],
} as const;

export const pillars = [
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
  { label: '실행', value: '설치 후 바탕화면 아이콘으로 실행' },
] as const;
