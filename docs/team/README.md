# 팀 역할표

누가 어느 영역을 맡는지 기록한다. 충돌을 막기 위해 **각자 `members/<이름>.md` 자기 파일만 수정**한다.
지금 누가 어떤 씬·프리팹을 편집 중인지는 이 문서가 아니라 Jira `In Progress` Task 담당자로 확인한다.

## 팀 구성

이 표는 팀 구성이 바뀔 때만 수정한다.

| 팀 | 구성원 | 팀 담당 영역 |
| --- | --- | --- |
| UI | [Seongung](members/seongung.md), [Yujeong](members/yujeong.md) | 시작화면·로비 UI, 멀티 접속(방 만들기·참가), HUD |
| Map | [Junseong](members/junseong.md), [Suwon](members/suwon.md) | 맵 생성, 방·환경 배치 |
| Monster·Player | [Bongmin](members/bongmin.md), [Yunji](members/yunji.md) | 괴물 AI, 플레이어 조작·상태 |

## 개인 파일 작성법

- `맡은 영역`에는 다른 사람이 수정 전에 물어봐야 하는 폴더·씬·시스템만 적는다. 한 영역은 한 사람만 적는다.
- 팀 안에서 아직 나누지 않았으면 `팀 공동`으로 적는다.
- `한 일`에는 머지된 작업을 Jira 키와 함께 한 줄씩 추가한다.
- 영역을 넘겨받을 때는 넘기는 사람 파일에서 지우고 받는 사람 파일에 추가하는 것을 같은 MR에서 한다.
