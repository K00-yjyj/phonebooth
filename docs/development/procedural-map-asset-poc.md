# 무료 에셋 기반 절차 생성 맵 프로토타입

Jira `S15P31E107-195`에서 절차 생성 공장 맵에 무료 에셋을 배치할 수 있는지 검증한 프로토타입이다.
외부 에셋 원본은 저장소에 포함하지 않는다.

## 사용한 외부 에셋

Unity Asset Store의 My Assets에서 다음 에셋을 각자 내려받아 원래 경로로 Import한다.

- SciFi Warehouse Kit
- Airduct BMT
- Locker HQ
- Industrial Tanks
- DS UK Public Telephone

빌더가 확인하는 경로는 다음과 같다.

```text
Assets/SciFi Warehouse Kit/
Assets/Airduct BMT/
Assets/Locker_HQ/
Assets/AssetsStore/Industrial_tanks/
Assets/danthaigames/DS UK Public Telephone/
```

에셋이 없으면 빌더가 경고를 출력하며 해당 장식은 생략한다. 맵 생성 코드는 외부 에셋 없이도 컴파일된다.

## 프로토타입 생성

1. Unity에서 프로젝트를 연다.
2. 필요한 외부 에셋을 Import한다.
3. `Tools > PHONE BOOTH > Build Procedural Factory Prototype`을 실행한다.
4. `Assets/_Project/Scenes/Sandbox/ProceduralFactoryPrototype.unity` 씬을 연다.
5. Play 모드로 실행한다.

빌더는 프로토타입용 설정, 재질, 프리팹과 테스트 씬을 다시 생성한다.

## 조작 및 확인

- `WASD`: 이동
- 마우스: 시점 회전
- `Esc`: 커서 잠금 해제
- `R`: 현재 Seed로 다시 생성
- `N`: 다음 Seed로 생성
- `F3`: Seed와 생성 결과 디버그 표시 전환

같은 Seed는 같은 방 배치와 연결 결과를 생성한다. 다른 Seed에서 방 배치가 달라지는지와 모든 방이 연결되는지를 확인한다.

## 범위

이 씬과 에셋은 기능 검증용이며 출시용 콘텐츠가 아니다. 외부 에셋의 저장소 포함 여부는 라이선스와 팀 합의를 확인한 뒤 별도로 결정한다.
