# Suwon

- 팀: Map
- Git 작성자: `suwon`

## 맡은 영역

- 환풍구 환경 모듈: `Assets/_Project/Prefabs/Environment/Vents/`
- 환풍구 배치·연결 보조 코드: `Assets/_Project/Scripts/MapGeneration/Vents/`
- 환풍구 단독 검증 씬: `Assets/_Project/Scenes/Sandbox/VentTest.unity`
- 환풍구 프리팹의 입구 방향, 충돌 영역, 진입 공간 규격 관리

## 할 일

- 괴물이 들어가고 나올 수 있는 환풍구 프리팹을 제작한다.
- 환풍구 앞쪽에 최소 1m의 이동 가능한 바닥 공간을 확보한다.
- 절차 생성된 방에 환풍구가 벽이나 다른 시설과 겹치지 않도록 배치 규칙을 만든다.
- 층마다 환풍구 2개를 배치할 수 있도록 생성기 연결 규격을 맞춘다.
- 봉민님이 구현한 `MonsterVent` 컴포넌트를 환풍구 프리팹에 연결한다.
- 다른 층의 환풍구 사이를 괴물이 이동할 수 있는지 검증한다.
- 방 배치와 시드가 달라져도 환풍구가 깨지거나 접근 불가능해지지 않는지 확인한다.

## 한 일