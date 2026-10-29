// 게임 소개 1차 페이지. 게임 파일 배포 위치가 정해지면 다운로드 버튼에 링크를 연결한다.
const pillars = [
  { title: '떨어져야 이긴다', body: '목표를 빨리 달성하려면 흩어져야 합니다.' },
  { title: '연결에는 대가가 따른다', body: '소통과 정보 공유는 위험한 장소에서만 할 수 있습니다.' },
  { title: '유용한 것은 시끄럽다', body: '편리한 장치일수록 괴물을 부릅니다.' },
  { title: '모르는 것이 무섭다', body: '괴물과 팀원의 위치, 사망 사실을 알려 주지 않습니다.' },
];

function App() {
  return (
    <>
      <header className="hero">
        <p className="eyebrow">1~4인 협동 공포 탈출 게임</p>
        <h1>Factory Escape</h1>
        <p className="lead">
          서로 떨어져 있기 때문에 협력해야 하고, 협력하기 위해 위험한 장소를 찾아가야 합니다.
        </p>
        <a className="button" href="#download">
          다운로드
        </a>
      </header>

      <main>
        <section>
          <h2>게임</h2>
          <p>
            폐쇄된 공장에 투입된 작업자들이 제한된 통신과 전화부스로 협력하고, 괴물을 피해 수리
            임무를 마친 뒤 탈출합니다. 멀리 있는 팀원과 대화하는 유일한 방법은 전화부스이고,
            전화부스의 벨과 통화 소리는 괴물을 부릅니다.
          </p>
          <ul className="pillars">
            {pillars.map((pillar) => (
              <li key={pillar.title}>
                <h3>{pillar.title}</h3>
                <p>{pillar.body}</p>
              </li>
            ))}
          </ul>
        </section>

        <section id="download">
          <h2>다운로드</h2>
          <p>게임 파일은 준비 중입니다. 공개되면 이곳에서 받을 수 있습니다.</p>
          <button className="button" type="button" disabled>
            준비 중
          </button>
          <dl className="requirements">
            <dt>지원 환경</dt>
            <dd>Windows PC</dd>
            <dt>인원</dt>
            <dd>1~4인 (온라인 협동, 참가 코드로 입장)</dd>
            <dt>실행</dt>
            <dd>
              압축을 풀고 실행 파일(.exe)을 실행합니다. 마이크가 있으면 음성 대화를 쓸 수 있습니다.
            </dd>
          </dl>
        </section>
      </main>

      <footer>
        <p>SSAFY 15기 자율 프로젝트 S15P31E107</p>
      </footer>
    </>
  );
}

export default App;
