# 단계 결과 보고서 칭호 (S15P31E107-442)

단계가 끝나면 팀원별 칭호를 보여 주기 위한 데이터와 계산이다. 400번 결과 화면(`RoundResultScreen`, `RoundResultPlayerRow`)에 연결했으며 한 사람당 표 순서의 최우선 대표 칭호 하나를 오른쪽에 표시한다. 상태 낙인이 정착한 뒤 칭호와 선정 기준이 나타난다. 서버 결과·공동 수상·0점 제외를 유지한다.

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

## 사이트 전적 (S15P31E107-462)

각 피어가 결과를 올릴 때 자기 칭호 종류 이름 배열 `titles`를 함께 보낸다(`GameResultReporter`, 결과 화면과 같은 `RoundTitles.Compute`). 백엔드는 `game_results.titles`에 쉼표로 저장하고 게임 상세의 `stats.titles`, 개인 전적의 `titles [{ kind, count }]`(많이 받은 순)로 돌려준다. 사이트는 종류 이름을 한국어 칭호로 바꿔 보여 준다(`frontend/src/lib/site.ts`의 `titleNames`). 칭호를 새로 추가하면 그 표에도 이름을 넣는다.

## 결과 화면 연결 (S15P31E107-400)

- Frontend 한영 표의 `roundTitle<Kind>`·`roundTitle<Kind>Rule` 14개 키를 사용한다.
- UI는 결과 인덱스가 `Winners`에 포함된 첫 칭호 하나를 오른쪽에 표시한다. 차순위 칭호를 다른 참가자에게 재배분하지 않으며 수상 조건이 없으면 비운다.
- 닉네임 옆 상태는 테두리 없는 수평 글자 도장이다. 탈출은 회백색 `(0.81, 0.79, 0.75)`, 사망은 연한 적갈색 `(0.79, 0.54, 0.46)`, 낙오는 갈색 `(0.69, 0.60, 0.49)`이다.
- 한 행의 도장 접근·반동·정착(0.07+0.06+0.08초), 대기 0.04초, 빠른 칭호 입력(0.18~0.38초)을 마친 뒤 0.12초 쉬고 다음 행을 공개한다. 최초 대기는 0.24초이며 모두 unscaled 시간이다. 무수상 행은 입력 없이 진행한다.
- 한영 글꼴·상태 색·서버 결과·성공/실패 커서·다음 판/복귀 조건은 유지한다. 언어 변경은 진행 중 공개를 취소하고 새 언어의 완성된 내용을 표시한다.
- 팀 약속은 서버 통계와 대표 칭호 표시를 허용하며 로컬 사용자만의 강조·자체 집계는 하지 않는다.
