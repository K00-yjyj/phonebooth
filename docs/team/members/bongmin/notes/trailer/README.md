# 게임 소개 영상: 콘티 6 영상 생성 작업 인계

콘티 원문은 `docs/design/콘티.md`. 이 폴더는 콘티 6(비밀번호 미션과 동료의 사망)을 Higgsfield로 생성하는 작업의 진행 상태, 장면샷, 프롬프트를 담는다. 다른 PC에서 이 문서만 보고 이어서 작업할 수 있게 적었다.

## 진행 상태 (2026-11-17)

| 장면 | 상태 |
| --- | --- |
| 6-A 주인공의 코드 확인 | 영상 완성. Higgsfield 기록의 8초 클립(코드 4827 → 부스 → 수화기) |
| 6-B 착신 전화 부스 | 장면샷·프롬프트 완성. 최종 프롬프트로 만든 영상은 아직 없음 |
| 6-C 비밀번호 전달 | 타임라인 확정, 장면샷 2장·프롬프트 2개 완성. 영상은 아직 없음 |
| 6-D 괴물의 습격 | 시작 전 |

콘티 8-A(AED 획득), 8-B(소생) 클립도 Higgsfield 기록에 4초짜리가 하나씩 있다. 완성 여부는 확인하지 않았다.

## 생성 설정

- 모델: Seedance 2.5, 레퍼런스 모드(omni reference). 한 번에 4~30초.
- 시작 프레임(start image)에 이 폴더의 장면샷 1장을 넣는다.
- 두 번째 작업자가 첫 프레임에 없는 컷은 플레이어 정면 전신 이미지 1장을 캐릭터 레퍼런스로 추가한다.
- 오디오 생성 켜기. 480p 드래프트로 먼저 확인하고 7일 안에 고해상도로 확정할 수 있다.

## 지켜야 할 규칙

실패한 시도에서 나온 것들이다.

- 작업자는 전원 같은 외형이다. 안전모 같은 구분 요소를 넣지 않는다.
- 괴물 크기는 수치로 쓰지 않고 장면샷으로 고정한다. 프롬프트에는 "첫 프레임 크기 그대로"만 쓴다. 거미괴물 실측은 높이 1.8 m, 다리 폭 3.3 m, 앞뒤 2.8 m이고 플레이어 키는 약 1.8 m다(`frames/scale_spider_vs_player.png`).
- 프롬프트에 "두 명의 작업자" 같은 인원 수를 쓰지 않는다. 처음부터 두 명이 함께 나온다.
- 부스·키패드·캐비닛은 문이 없는 벽에 둔다. `LongCorridor_A`(HorrorKit)의 문은 왼쪽 벽 z=9, 오른쪽 벽 z=15, 양 끝 z=0·24다.
- 같은 장소를 쓰는 장면은 소품 배치를 똑같이 유지한다. B와 C의 동료 A 쪽은 오른쪽 벽에 부스, 왼쪽 벽에 키패드와 은신 캐비닛이다.
- 전화벨은 첫 프레임부터 받을 때까지 끊기지 않는다. 사이렌이 아니라 `Telephone_BellLoop.wav` 같은 금속 기계식 벨이다. 편집에서 실제 에셋으로 덮는 것이 가장 확실하다.
- 카메라는 액션영화처럼 움직이고 명암대비를 강하게 준다. 고정 카메라는 쓰지 않는다.
- 전화를 받는 작업자는 느긋하지 않다. 은신 캐비닛에 숨어 있다가 주변을 살피며 나와 부스로 급히 뛰어든다.
- 한국어 대사("사, 팔, 이, 칠")는 생성 음성이 부정확할 수 있어 편집에서 따로 녹음해 얹는다.

## 장면샷

| 파일 | 용도 |
| --- | --- |
| `frames/bc_start.png` | 6-B 시작 프레임. 달리는 작업자, 뒤쫓는 거미괴물, 부스, 키패드, 캐비닛 |
| `frames/c1_protagonist.png` | 6-C 주인공 컷. 부스 안 주인공, 뒤에 코드 단말기(4827, 타이머 한 칸) |
| `frames/c2_colleague.png` | 6-C 동료 A 컷. 부스 안 동료 A, 맞은편 키패드 |
| `frames/scale_spider_vs_player.png` | 크기 비례 확인용 |

### 다시 렌더링하기

프로젝트를 Unity로 열어 둔 상태에서 실행한다. 미리보기 씬에서 찍으므로 프로젝트 파일은 바뀌지 않는다.

```
python docs/team/members/bongmin/notes/trailer/tools/render_frame.py bc_start
```

- 배치·카메라·조명은 `tools/configs/<이름>.json`에서 바꾼다. `ACTORS`가 캐릭터와 소품, `CAMPOS`·`CAMLOOK`·`FOV`가 카메라, `EXTRA`가 추가 조명이다.
- 결과는 `frames/<이름>.png`에 덮어쓴다.
- 부스 안에 세운 캐릭터는 방향에 따라 머리가 문틀에 가려진다. 렌더링 뒤 이미지를 꼭 확인한다.

## 6-B 타임라인과 프롬프트 (11초)

시작 프레임 `frames/bc_start.png`, 캐릭터 레퍼런스 1장.

| 초 | 내용 |
| --- | --- |
| 0–4 | 작업자가 카메라 쪽으로 전력 질주, 거미괴물이 바로 뒤에서 추격. 부스를 지나 화면 밖으로 |
| 4–5 | 빈 복도, 벨만 울림 |
| 5–8 | 왼쪽 벽 캐비닛 문이 열리고 작업자가 주변을 살피며 나옴 |
| 8–11 | 부스로 뛰어들어 수화기를 듦. 벨 멈춤 |

```
Action thriller, one continuous 11-second shot, no cuts.

The phone inside the red booth is already ringing in the very first frame and keeps ringing loudly, without a single pause, until the handset is picked up.

All repairmen wear the same uniform: white coverall with orange stripes, dark tactical vest, hood, gas mask with amber lenses, black gloves, exactly like the reference image.

0-4s: The repairman sprints straight toward the camera in full panic, arms pumping. The giant spider monster charges right behind him, legs hammering the floor, almost catching him. Keep the monster exactly as large as in the first frame: as tall as the man and much wider than him. The handheld camera races backward, low and shaking hard, as they blast past the red phone booth and out of frame toward the camera. They are gone for good and never return.

4-5s: The corridor is empty and still. The phone keeps ringing.

5-8s: The camera swings to the metal cabinet with slatted doors on the left wall. One door creaks open a few centimeters. A repairman peeks out from inside, snaps his head left and right, then steps out of the cabinet and creeps two careful steps forward, glancing over his shoulder. He was hiding in there the whole time. Only one person comes out.

8-11s: He suddenly sprints across the corridor to the red phone booth on the right wall, yanks its glass door open and rushes inside. He grabs the phone handset from the shelf and presses it to the side of his gas mask, breathing hard. The ringing stops at that exact moment. The camera whips after him and pushes in fast to a close-up through the booth glass, lit red.

After the chase he is the only character. Nobody else appears and the monster does not come back. The phone booth, the cabinet, the keypad machine and the corridor stay exactly where they are in the first frame.

Look: high contrast, deep black shadows, red light from the booth, hard white wall lamps, motion blur on fast movement.

Audio: a loud old mechanical telephone bell, a real metal bell, ringing continuously from 0s to 10s over everything else. Not a siren, not an alarm. First four seconds: pounding boots, a muffled scream through a gas mask, heavy skittering legs. Then a metal cabinet door creaking, cautious footsteps, running boots, the booth door banging, a handset click and the bell cutting off, heavy breathing. No music, no dialogue.
```

## 6-C 타임라인과 프롬프트 (12초, 클립 2개)

주인공은 4827을 정확하고 또박또박, 적당한 속도로 불러 준다. 말이 끝나는 순간 단말기의 타이머 마지막 칸이 꺼지고 숫자가 바뀌지만 주인공은 보지 못한다. 동료 A는 이미 만료된 4827을 눌러 오류와 사이렌이 난다.

| 초 | 장소 | 내용 |
| --- | --- | --- |
| 0–2.5 | 주인공 부스 | "사, 팔". 뒤에 4827과 타이머 마지막 한 칸 |
| 2.5–4.5 | 동료 A 부스 | 수화기를 대고 숫자마다 끄덕임 |
| 4.5–6 | 주인공 부스 | "이, 칠". 마지막 칸이 꺼지고 숫자가 바뀜. 주인공은 못 봄 |
| 6–12 | 동료 A | 부스에서 나와 키패드에 4, 8, 2, 7, OK → 오류, 사이렌 |

장소가 두 곳이라 클립 2개로 뽑는다. 편집에서 클립 1을 반으로 잘라 그 사이에 클립 2의 앞 2초를 끼운다.

### 클립 1: 주인공 (6초)

시작 프레임 `frames/c1_protagonist.png`.

```
Tense thriller, one continuous 6-second shot, no cuts. The repairman in the phone booth is the only character.

0-4s: Inside the red-lit phone booth, the repairman holds the phone handset to the side of his gas mask and reads out four numbers clearly and steadily, one after another, at a normal confident pace. He looks straight ahead, never behind him. Behind him on the wall, the code machine shows 4827 in red digits, with one last red segment glowing on the timer bar under the number. The handheld camera slowly pushes in.

4-6s: The moment he finishes speaking, the last red segment on the timer bar goes dark and the digits on the machine flicker and change to a different four-digit number. He does not notice. He calmly hangs up the handset. The camera racks focus from him to the changed number.

The booth, the code machine and the corridor stay exactly as in the first frame.

Look: high contrast, deep black shadows, red light inside the booth, hard white wall lamp.

Audio: a muffled male voice through a gas mask calmly saying four numbers, quiet room tone, a soft electronic click when the number changes, the handset being hung up. No music.
```

### 클립 2: 동료 A (8초)

시작 프레임 `frames/c2_colleague.png`.

```
Tense thriller, one continuous 8-second shot, no cuts. The repairman in the phone booth is the only character. Nobody else ever appears.

0-2s: Inside the red-lit phone booth on the right, the repairman holds the phone handset pressed to the side of his gas mask, listening hard to a thin distorted voice. He nods sharply four times.

2-4s: He slams the handset down, shoves the glass door open, bursts out of the booth and runs across the corridor to the green keypad machine on the left wall. The handheld camera whips after him.

4-6s: Close on the keypad. His gloved finger punches four buttons fast: 4, 8, 2, 7, then OK. Each press gives a hard click and the digits light up on the small display.

6-8s: The display flashes red, the keypad buzzes harshly, and a loud warning siren starts wailing. A red emergency light pulses over the whole corridor. He jerks his hand back and freezes, staring at the keypad. The camera pushes in on his gas mask as the red light sweeps across it.

The phone booth, the keypad machine, the cabinet and the corridor stay exactly where they are in the first frame.

Look: high contrast, deep black shadows, red light from the booth, hard white wall lamps, motion blur on fast movement.

Audio: a thin distorted voice over a phone line, heavy breathing through a gas mask, the handset slamming, the booth door banging, running boots, four hard button clicks and a confirm beep, then a harsh error buzz and a wailing warning siren that keeps going to the end. No music.
```

## 남은 일과 알려진 문제

- 6-B, 6-C를 위 프롬프트로 생성해 결과를 확인한다. 어긋나면 장면샷 구도나 문장을 고친다.
- 숫자가 바뀌는 순간이 흐리게 나오면 단말기만 크게 잡은 1초 클로즈업을 따로 뽑아 끼운다.
- 6-A 영상의 부스는 영국식 "TELEPHONE" 부스로 그려졌다. 게임의 실제 부스는 유리로 된 "PHONE" 부스이고 B·C 장면샷은 실제 부스다. 통일하려면 6-A를 실제 부스 장면샷으로 다시 뽑아야 한다.
- 6-D는 콘티에 "스토커 괴물이 나타남"과 "거미괴물이 공격"이 섞여 있다. B에서 거미괴물로 정했으니 D도 거미괴물로 맞추는 것이 자연스럽다. 팀 확인이 필요하다.
- `bc_start.png`에서 달리는 작업자가 부스 조명 때문에 붉게 보인다. 그래서 프롬프트에 유니폼 색을 적고 캐릭터 레퍼런스를 추가한다.
