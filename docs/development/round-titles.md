# 단계 결과 보고서 칭호 (S15P31E107-442)

단계가 끝나면 리썰 컴퍼니처럼 팀원별 칭호를 보여 주기 위한 데이터와 계산이다. **화면 표시는 아직 없다.** 결과 화면(`RoundResultScreen`, `RoundResultPlayerRow`)은 UI 담당 영역이라 이 문서의 API로 붙인다.

## 데이터

서버의 `RoundStats`(`Scripts/Escape`)가 한 단계 동안 플레이어마다 잰다. 결과를 확정할 때 `ElevatorSync`가 `RoundPlayerResult`에 실어 모든 피어에 보내므로, 결과 화면은 받은 배열만으로 계산한다.

| 필드 | 뜻 |
| --- | --- |
| `MissionsDone` | 장치를 조작해 끝낸 미션 수(`MissionDirector.CompletionsBy`) |
| `Hits` | 받은 피격 수(누적. 체력 칸 `PlayerHealth.Hits`와 달리 회복·부활해도 줄지 않음) |
| `SurvivalSeconds` | 살아 있던 시간(재세동기 부활 뒤도 이어서 더함) |
| `Distance` | 살아 있는 동안 걸은 m(한 프레임 1 m 넘는 순간이동 제외) |
| `CallSeconds` | 그 사람이 든 부스가 통화 중인 시간 |
| `Mimicked` | 괴물이 그 사람 목소리를 흉내 낸 횟수 |
| `Chased` | 괴물이 그 사람을 쫓기 시작한 횟수 |
| `DiedInCall` | 통화 중(0.5초 안)에 죽은 적이 있는지 |

## 칭호 계산

`RoundTitles.Compute(results)`가 `List<RoundTitle>`을 돌려준다. 각 칭호는 `Kind`, `Winners`(결과 배열 인덱스, 동점이면 여럿), `Value`(1위 값), `NameKey`·`RuleKey`(Frontend 번역 키)를 가진다. **값이 0이면 그 칭호는 없고, 동점이면 모두 받는다.** 모든 피어가 같은 배열로 계산하므로 같은 결과가 나온다.

| `Kind` | 칭호 | 기준 | `Value` |
| --- | --- | --- | --- |
| `EmployeeOfTheMonth` | 이달의 우수사원 | 미션 완료 1위 | 미션 수 |
| `SalaryThief` | 월급 루팡 | 미션 0개인 사람 중 생존 시간 1위 | 초 |
| `WalkingSandbag` | 걸어 다니는 샌드백 | 피격 1위 | 피격 수 |
| `MonstersFavorite` | 최애의 아이 | 괴물 흉내 + 추격 합산 1위 | 횟수 |
| `DiedInMeeting` | 회의 중 사망 | 통화 중 사망(1위가 아니라 해당자 전원) | 해당자 수 |
| `Marathoner` | 마라토너 | 이동 거리 1위 | m |
| `LastSurvivor` | 최후의 생존자 | 생존 시간 1위 | 초 |

## 화면에 붙일 때

- 번역 키는 `roundTitle<Kind>`(칭호 이름)와 `roundTitle<Kind>Rule`(기준 설명)이다. 예: `roundTitleEmployeeOfTheMonth` = `이달의 우수사원` / `EMPLOYEE OF THE MONTH`, `roundTitleEmployeeOfTheMonthRule` = `미션 완료 1위` / `MOST MISSIONS DONE`. Frontend 표에 14개 키를 추가해야 한다.
- 팀 약속(`team-agreements.md` 공통 라운드 결과 행)은 아직 "결과 화면에 로컬 참가자별 제목·강조·통계를 넣지 않는다"이다. 칭호를 표시할 때 이 약속을 함께 바꾼다.
