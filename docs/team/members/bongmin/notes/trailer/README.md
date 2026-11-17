# 게임 소개 영상: 콘티 6 영상 생성 작업 인계

콘티 원문은 `docs/design/콘티.md`. 이 폴더는 콘티 6(비밀번호 미션과 동료의 사망)을 Higgsfield로 생성하는 작업의 생각 방식, 작업 순서, 진행 상태, 장면샷, 프롬프트를 담는다. 다른 PC에서 이 문서만 보고 같은 방식으로 이어서 작업할 수 있게 적었다.

읽는 순서: 1 → 2 → 3을 먼저 읽고, 4에서 지금 쓸 프롬프트를 가져간다.

## 1. 작업 철학

영상 모델은 글을 정확히 따르지 않는다. 그래서 **틀리면 안 되는 것은 글이 아니라 첫 프레임에 넣는다.** 이 한 줄이 아래 모든 방식의 이유다.

### 1.1 틀리면 안 되는 것은 장면샷이 정한다

- 소품의 생김새와 위치, 괴물과 사람의 크기 비례, 등장인물, 조명은 **실제 게임 프리팹으로 렌더링한 장면샷(시작 프레임)** 에 넣는다.
- 프롬프트는 장면샷에 이미 있는 것들이 **어떻게 움직이는지**만 말한다.
- 근거: 글로 "높이 1.8 m, 폭 3.3 m"라고 쓴 거미괴물은 개만 한 크기로 나왔다. 부스가 없는 장면샷으로 돌리자 작업자가 벽의 단말기 안으로 들어갔다. 같은 내용을 장면샷에 넣자 둘 다 해결됐다.

### 1.2 게임에 실제로 있는 것만 쓴다

- 소개 영상은 게임을 보여 주는 영상이다. 부스, 키패드, 코드 단말기, 숨는 곳, 괴물, 작업자는 전부 프로젝트의 프리팹을 쓴다. 모델이 지어낸 소품은 쓰지 않는다.
- 배치도 게임에서 가능한 배치여야 한다. 복도 문을 막는 부스는 장면샷 단계에서 반려됐다.
- 숨는 곳은 게임의 은신 에셋(`HidingBarrel`, `HidingCabinet`)을 쓴다. 캐비닛은 줄무늬 문이 환풍구로 읽혀 벽에서 사람이 나오는 영상이 됐다. 그래서 **드럼통**으로 확정했다.
- 게임 규칙과 어긋나는 사건을 만들지 않는다. 코드 만료는 단말기의 남은 시간 막대가 꺼지는 것으로, 오입력은 경보로 보여 준다. 둘 다 실제 미션 규칙이다.

### 1.3 먼저 초 단위로 합의하고, 그다음에 프롬프트를 쓴다

- 순서는 항상 **초 단위 타임라인 → 확인 → 장면샷 → 프롬프트**다. 타임라인에서 이야기를 고치는 것은 한 줄이면 되지만, 영상을 뽑은 뒤에 고치면 크레딧과 시간이 든다.
- 타임라인 단계에서 정하는 것: 누가 언제 무엇을 하는지, 사건의 원인이 무엇인지, 소리가 언제 시작하고 끝나는지.
- 실제 사례: C장면의 첫 안은 "주인공이 느긋하게 불러 줘서 코드가 만료됨"이었다. 타임라인 단계에서 "주인공은 정확하고 또박또박 부른다. 말이 끝나는 순간 운 나쁘게 타이머가 끝난다"로 바로잡았다. 영상을 뽑기 전이라 비용이 들지 않았다.

### 1.4 프롬프트는 모델이 틀린 지점을 막는 문장으로 쓴다

- 프롬프트의 문장 대부분은 실패에서 나왔다. 실패가 나오면 문장을 꾸미지 말고 **무엇이 왜 틀렸는지 영상을 프레임 단위로 확인한 뒤** 그 원인을 막는 문장을 넣거나 장면샷을 고친다.
- 수치·인원 수처럼 모델이 엉뚱하게 해석하는 말은 뺀다. 대신 "첫 프레임 크기 그대로", "한 명만 나온다", "돌아오지 않는다"처럼 결과를 직접 말한다.
- 영상이 어긋났을 때 먼저 의심할 순서: 장면샷에 그것이 있는가 → 프롬프트가 장면샷과 모순되는가 → 한 번에 너무 많은 것을 시켰는가.

### 1.5 연출 방향

- 인터뷰의 태연함과 현장의 긴박함이 대비되는 코믹 호러다. 현장 장면은 **액션영화처럼** 찍는다. 핸드헬드, 빠른 팬, 밀고 들어가는 카메라, 강한 명암대비. 고정 카메라와 느긋한 연기는 반려됐다.
- 작업자는 전원 같은 외형이다. 게임에서 모든 플레이어가 같은 모습이기 때문이다. 누가 누구인지는 동선과 컷 순서로 구분한다.
- 대사는 한국어다.

## 2. 작업 순서

새 장면(예: 6-D, 콘티 8, 9)도 같은 순서로 한다.

1. `docs/design/콘티.md`에서 장면을 읽고 **초 단위 타임라인**을 쓴다. 사운드 타임라인도 같이 쓴다.
2. 타임라인을 확인받는다. 사건의 원인과 인물의 태도를 여기서 확정한다.
3. **장면샷을 렌더링한다**(3장 참고). 그 장면에 나오는 소품·인물·괴물을 모두 넣는다. 앞뒤 장면과 같은 장소면 배치를 그대로 둔다.
4. 장면샷을 눈으로 확인한다. 문을 막은 소품, 가려진 머리, 조명에 묻힌 인물이 없는지 본다.
5. **프롬프트를 쓴다**(5장의 틀). 타임라인을 초 구간별로 옮기고, 6장의 규칙 문장을 넣는다.
6. Higgsfield에서 생성한다. 먼저 480p 드래프트로 동선을 본다.
7. 결과를 프레임 단위로 확인한다. 어긋나면 1.4의 순서로 원인을 찾아 장면샷이나 문장을 고친다.
8. 확정된 장면샷·프롬프트·결과 판단을 이 문서에 반영한다.

## 3. 장면샷

| 파일 | 용도 |
| --- | --- |
| `frames/bc_start_barrel.png` | **현재 사용.** B+C 시작 프레임. 달리는 작업자, 거미괴물, 오른쪽 벽 부스, 왼쪽 벽 키패드와 파란 드럼통 |
| `frames/c1_protagonist.png` | C의 주인공 컷. 부스 안 주인공, 뒤에 코드 단말기(4827, 타이머 한 칸) |
| `frames/c2_colleague.png` | C의 동료 A 컷. 부스 안 동료 A, 맞은편 키패드. 캐비닛 배치라 드럼통 버전과 숨는 곳이 다르다 |
| `frames/bc_start.png` | 이전 버전(캐비닛). 벽 환풍구에서 나오는 것처럼 나와 쓰지 않는다 |
| `frames/ref_player_front.png` | 작업자 외형 레퍼런스 |
| `frames/ref_spider_front.png` | 거미괴물 외형 레퍼런스(필요할 때만) |
| `frames/scale_spider_vs_player.png` | 크기 비례 확인용. 거미괴물 높이 1.8 m, 다리 폭 3.3 m, 앞뒤 2.8 m, 플레이어 키 약 1.8 m |

### 다시 렌더링하기

프로젝트를 Unity로 열어 둔 상태에서 실행한다. 미리보기 씬에서 찍으므로 프로젝트 파일은 바뀌지 않는다. `unity` CLI와 Pipeline 패키지가 필요하다.

```
python docs/team/members/bongmin/notes/trailer/tools/render_frame.py bc_start_barrel
```

- 설정은 `tools/configs/<이름>.json`이다. `ACTORS`가 캐릭터와 소품(프리팹 경로, 위치, 방향, 애니메이션 자세), `CAMPOS`·`CAMLOOK`·`FOV`가 카메라, `EXTRA`가 추가 조명, `AMB`가 환경광이다.
- 새 장면샷은 기존 json을 복사해 이름을 바꾸고 값을 고친다. 결과는 `frames/<이름>.png`에 저장된다.
- 복도는 `Prefabs/Rooms/HorrorKit/Rooms/LongCorridor_A`(폭 6 m, 길이 24 m)다. **문 위치는 왼쪽 벽 z=9, 오른쪽 벽 z=15, 양 끝 z=0·24**다. 소품은 이 자리를 피해 둔다.
- 환경광을 어둡게 덮어써서 호러 분위기를 만들고, 부스 안에 붉은 조명, 인물 근처에 흰 조명을 추가한다. 인물이 붉은 조명에 묻히면 외형이 틀어지므로 흰 조명으로 보이게 한다.
- 부스 안에 세운 인물은 방향에 따라 머리가 문틀에 가려 머리 없는 사람처럼 보인다. 렌더링 뒤 반드시 이미지를 본다.
- 자세는 애니메이션 클립을 한 프레임 샘플링해 만든다. 달리기는 `Fast Run`, 서 있기는 `Idle`, 웅크리기는 `HumanM@Crouch01_Idle`, 거미괴물 달리기는 `Monster_SpiderCrab_Rig|Run`이다.

## 4. 진행 상태와 지금 쓸 프롬프트 (2026-11-17)

| 장면 | 상태 |
| --- | --- |
| 6-A 주인공의 코드 확인 | 영상 완성(8초). 코드 4827 → 부스 → 수화기 |
| 6-B 착신 전화 부스 | 따로 생성한 결과가 괜찮다는 판단. 단, 캐비닛 장면샷이라 작업자가 벽 환풍구 같은 곳에서 나옴 |
| 6-C 비밀번호 전달 | 따로 생성한 결과가 괜찮다는 판단 |
| **6-B+C 한 번에(약 25초)** | **다음 할 일.** 드럼통 장면샷과 프롬프트 완성. 이 프롬프트로 만든 영상은 아직 없음 |
| 6-D 괴물의 습격 | 시작 전 |

콘티 8-A(AED 획득), 8-B(소생) 클립도 Higgsfield 기록에 4초짜리가 하나씩 있다. 완성 여부는 확인하지 않았다.

### 생성 설정

- 모델: Seedance 2.5, 레퍼런스 모드(omni reference). 한 번에 4~30초.
- 오디오 생성 켜기. 480p 드래프트로 먼저 확인하고 7일 안에 고해상도로 확정할 수 있다.
- 생성 기록에는 프롬프트가 남지 않는다. 쓴 프롬프트는 이 문서에 남긴다.

### 6-B+C 한 번에 (25초): 현재 프롬프트

- 시작 프레임: `frames/bc_start_barrel.png`
- 레퍼런스 1: `frames/ref_player_front.png`
- 레퍼런스 2: `frames/c1_protagonist.png`

| 초 | 내용 |
| --- | --- |
| 0–4 | 작업자가 카메라 쪽으로 전력 질주, 거미괴물이 바로 뒤에서 추격. 부스를 지나 화면 밖으로 |
| 4–5 | 빈 복도, 벨만 울림 |
| 5–8 | 드럼통 뚜껑이 들리고 작업자가 주변을 살피며 나옴 |
| 8–11 | 부스로 뛰어들어 수화기를 듦. 벨 멈춤. "여보세요?" |
| 11–15 | (컷) 주인공 부스. "사, 팔, 이, 칠." 말이 끝나는 순간 타이머 마지막 칸이 꺼지고 숫자가 바뀜. 주인공은 못 봄 |
| 15–18 | (컷) 동료 A가 "사팔이칠"을 되뇌며 부스에서 나와 키패드로 |
| 18–21 | 키패드에 4, 8, 2, 7, OK |
| 21–25 | 붉은 번쩍임, 버저, 사이렌. 굳어 버림. "어...?" |

```
Action thriller, 25 seconds. All spoken dialogue is in Korean. No subtitles, no on-screen text.

The phone inside the red booth is already ringing in the very first frame and keeps ringing loudly, without a single pause, until the handset is picked up.

All repairmen wear the same uniform: white coverall with orange stripes, dark tactical vest, hood, gas mask with amber lenses, black gloves, exactly like reference image 1.

0-4s: The repairman sprints straight toward the camera in full panic, arms pumping. The giant spider monster charges right behind him, legs hammering the floor, almost catching him. Keep the monster exactly as large as in the first frame: as tall as the man and much wider than him. The handheld camera races backward, low and shaking hard, as they blast past the red phone booth and out of frame toward the camera. They are gone for good and never return.

4-5s: The corridor is empty and still. The phone keeps ringing.

5-8s: The camera swings to the big blue plastic drum barrel standing by the left wall. Its lid lifts a few centimeters and a repairman's gas mask peeks out from inside the barrel. He snaps his head left and right, pushes the lid off, climbs out of the barrel and creeps two careful steps forward, glancing over his shoulder. He was hiding inside the barrel the whole time. Only one person comes out, and only from the barrel, not from any wall, door or vent.

8-11s: He suddenly sprints across the corridor to the red phone booth on the right wall, yanks its glass door open and rushes inside. He grabs the phone handset and presses it to the side of his gas mask. The ringing stops at that exact moment. Breathing hard, he says in Korean: "여보세요?"

HARD CUT.

11-15s: A different phone booth in another dark corridor, exactly like reference image 2. Another repairman in the same uniform stands inside the red-lit booth holding a handset. On the wall behind him a code machine shows 4827 in red digits with one last red segment glowing on its timer bar. He says in Korean, clearly and steadily at a normal pace: "사, 팔, 이, 칠." He looks straight ahead, never behind him. The moment he finishes, the last timer segment goes dark and the digits flicker and change to a different four-digit number. He does not notice and hangs up.

HARD CUT.

15-18s: Back in the first corridor. The repairman in the red phone booth nods, mutters in Korean "사팔이칠, 사팔이칠", slams the handset down, shoves the glass door open and runs across the corridor to the green keypad machine on the left wall. The camera whips after him.

18-21s: Close on the keypad. His gloved finger punches four buttons fast: 4, 8, 2, 7, then OK. Each press gives a hard click and the digits light up on the small display.

21-25s: The display flashes red, the keypad buzzes harshly, and a loud warning siren starts wailing. A red emergency light pulses over the whole corridor. He jerks his hand back and freezes, staring at the keypad. He says in Korean, confused: "어...?" The camera pushes in on his gas mask as the red light sweeps across it.

The monster never comes back after the chase. The phone booth, the blue barrel, the keypad machine and the corridor stay exactly where they are in the first frame.

Look: high contrast, deep black shadows, red light from the booth, hard white wall lamps, handheld camera, motion blur on fast movement.

Audio: a loud old mechanical telephone bell, a real metal bell, ringing continuously from 0s to 10s. Not a siren, not an alarm. Pounding boots, a muffled scream through a gas mask and heavy skittering legs in the first four seconds. A plastic barrel lid scraping, cautious footsteps, running boots, the booth door banging, a handset click and the bell cutting off. Korean voices muffled by gas masks. A soft electronic click when the number changes. The handset slamming, running boots, four hard button clicks and a confirm beep, then a harsh error buzz and a wailing warning siren to the end. No music.
```

이 프롬프트에서 아직 확인되지 않은 것:

- 가운데 주인공 컷(11–15초)은 시작 프레임이 아니라 레퍼런스로만 잡혀 있다. 단말기 숫자나 부스 모양이 흔들리면, 따로 뽑은 C 주인공 클립을 그 구간에 편집으로 끼운다.
- 한국어 대사 네 줄("여보세요?", "사, 팔, 이, 칠.", "사팔이칠, 사팔이칠", "어...?")은 임시 문구다. 발음이 틀리면 편집에서 목소리를 따로 녹음해 덮는다.
- 25초 원테이크는 뒤로 갈수록 소품과 인물이 변형되기 쉽다. 뒤쪽이 무너지면 11초(전화를 받는 순간)에서 잘라 뒷부분만 다시 뽑는다.

### 나눠서 뽑을 때 쓰는 프롬프트

한 번에 뽑은 결과가 무너질 때의 대안이다. 따로 생성했을 때 결과가 괜찮았다.

**B만 (11초).** 시작 프레임 `frames/bc_start_barrel.png`, 레퍼런스 `frames/ref_player_front.png`. 위 프롬프트의 첫 문단을 `Action thriller, one continuous 11-second shot, no cuts.`로 바꾸고 0–11초 구간과 마지막 세 문단(고정, Look, Audio)만 남긴다. Audio에서는 수화기 소리 이후를 지운다.

**C 주인공 (6초).** 시작 프레임 `frames/c1_protagonist.png`.

```
Tense thriller, one continuous 6-second shot, no cuts. The repairman in the phone booth is the only character. Spoken dialogue is in Korean.

0-4s: Inside the red-lit phone booth, the repairman holds the phone handset to the side of his gas mask and says in Korean, clearly and steadily at a normal confident pace: "사, 팔, 이, 칠." He looks straight ahead, never behind him. Behind him on the wall, the code machine shows 4827 in red digits, with one last red segment glowing on the timer bar under the number. The handheld camera slowly pushes in.

4-6s: The moment he finishes speaking, the last red segment on the timer bar goes dark and the digits on the machine flicker and change to a different four-digit number. He does not notice. He calmly hangs up the handset. The camera racks focus from him to the changed number.

The booth, the code machine and the corridor stay exactly as in the first frame.

Look: high contrast, deep black shadows, red light inside the booth, hard white wall lamp.

Audio: a male voice muffled by a gas mask calmly saying four numbers in Korean, quiet room tone, a soft electronic click when the number changes, the handset being hung up. No music.
```

**C 동료 A (8초).** 시작 프레임 `frames/c2_colleague.png`.

```
Tense thriller, one continuous 8-second shot, no cuts. The repairman in the phone booth is the only character. Nobody else ever appears.

0-2s: Inside the red-lit phone booth on the right, the repairman holds the phone handset pressed to the side of his gas mask, listening hard to a thin distorted voice. He nods sharply four times.

2-4s: He slams the handset down, shoves the glass door open, bursts out of the booth and runs across the corridor to the green keypad machine on the left wall. The handheld camera whips after him.

4-6s: Close on the keypad. His gloved finger punches four buttons fast: 4, 8, 2, 7, then OK. Each press gives a hard click and the digits light up on the small display.

6-8s: The display flashes red, the keypad buzzes harshly, and a loud warning siren starts wailing. A red emergency light pulses over the whole corridor. He jerks his hand back and freezes, staring at the keypad. The camera pushes in on his gas mask as the red light sweeps across it.

The phone booth, the keypad machine and the corridor stay exactly where they are in the first frame.

Look: high contrast, deep black shadows, red light from the booth, hard white wall lamps, motion blur on fast movement.

Audio: a thin distorted voice over a phone line, heavy breathing through a gas mask, the handset slamming, the booth door banging, running boots, four hard button clicks and a confirm beep, then a harsh error buzz and a wailing warning siren that keeps going to the end. No music.
```

편집 순서: C 주인공 0–2.5초 → C 동료 A 0–2초 → C 주인공 2.5–6초 → C 동료 A 2–8초.

## 5. 프롬프트의 틀

모든 프롬프트가 같은 순서를 따른다. 새 장면도 이 순서로 쓴다.

1. **장르, 길이, 컷 구조** 한 줄. 예: `Action thriller, one continuous 11-second shot, no cuts.`
2. **처음부터 끝까지 유지되는 상태.** 예: 벨이 첫 프레임부터 울린다.
3. **인물 외형** 한 문단. 전원 같은 유니폼이라고 쓰고 레퍼런스를 가리킨다.
4. **초 구간별 행동.** 구간마다 인물의 행동, 감정, 카메라 움직임을 함께 쓴다. 장소가 바뀌면 `HARD CUT.`을 따로 한 줄로 쓴다.
5. **고정 문장.** 누가 다시 나오지 않는지, 어떤 소품이 첫 프레임 그대로인지.
6. **Look.** 명암, 조명 색, 카메라 질감.
7. **Audio.** 소리를 시간 순서대로. 벨의 시작·끝 초를 적고, 사이렌이 아니라고 적는다. `No music.`으로 끝낸다.

프롬프트 본문은 영어로 쓰고, 대사만 한글로 따옴표 안에 넣는다.

## 6. 실패 기록과 그래서 생긴 규칙

| 실패 | 원인 | 규칙 |
| --- | --- | --- |
| 거미괴물이 개만 한 크기로 나옴 | 크기를 수치로만 적음 | 괴물과 사람을 실제 비례로 장면샷에 넣고 "첫 프레임 크기 그대로"라고 쓴다 |
| 작업자가 2명이어야 하는데 3명 | "두 명의 동일한 작업자"라고 적자 둘이 처음부터 함께 나옴 | 인원 수를 쓰지 않는다. "한 명만 나온다", "돌아오지 않는다"로 쓴다 |
| 부스가 아니라 벽의 단말기로 들어감 | 장면샷에 부스가 없었음 | 그 장면에 쓰이는 소품은 전부 장면샷에 넣는다 |
| 부스가 복도 문을 가로막음 | 문 위치를 확인하지 않고 배치 | 소품은 문이 없는 벽에 둔다. 문 좌표는 3장 참고 |
| B와 C에서 키패드 위치가 다름 | 장면마다 장면샷을 따로 구성 | 같은 장소를 쓰는 장면은 소품 배치를 똑같이 유지한다 |
| 벽 환풍구 같은 데서 사람이 나옴 | 캐비닛의 줄무늬 문이 환풍구로 읽힘 | 숨는 곳은 드럼통. "벽, 문, 환풍구에서 나오지 않는다"를 적는다 |
| 전화 받는 사람이 태평하게 걸어옴 | 연기 지시가 장르와 안 맞음 | 숨어 있다가 살피며 나와 급하게 뛰어든다 |
| 벨이 사이렌처럼 들릴 우려 | 소리 묘사가 모호 | 금속 기계식 벨이라고 쓰고 사이렌·경보가 아니라고 적는다. 편집에서 `Telephone_BellLoop.wav`로 덮는 것이 가장 확실하다 |
| 벨이 중간부터 울림 | 시작 시점을 안 적음 | "첫 프레임부터 이미 울리고 있고 받을 때까지 끊기지 않는다"를 맨 위에 둔다 |
| 안전모로 인물을 구분하려 함 | 게임 설정과 다름 | 작업자는 전원 같은 외형이다 |
| 고정 카메라가 밋밋함 | 연출 방향과 다름 | 핸드헬드, 휩팬, 푸시인, 강한 명암대비 |
| 장면샷의 인물 머리가 사라짐 | 부스 문틀에 가려짐 | 렌더링 뒤 이미지를 직접 확인한다 |

## 7. 남은 일

- **B+C 25초를 4장의 프롬프트로 생성하고 결과를 확인한다.** 드럼통에서 나오는지, 인물 수, 괴물 크기, 주인공 컷의 숫자 변화, 한국어 대사를 본다.
- 6-D를 2장의 순서로 시작한다. 콘티에 "스토커 괴물이 나타남"과 "거미괴물이 공격"이 섞여 있다. B에서 거미괴물로 정했으니 D도 거미괴물로 맞추는 것이 자연스럽다. 팀 확인이 필요하다. C의 마지막(사이렌, 키패드 앞에서 굳은 동료 A)에서 그대로 이어지므로 같은 복도 배치를 쓴다.
- 6-A 영상의 부스는 모델이 그린 영국식 "TELEPHONE" 부스다. 게임의 실제 부스는 유리로 된 "PHONE" 부스이고 B·C 장면샷은 실제 부스다. 통일하려면 6-A를 실제 부스 장면샷으로 다시 뽑아야 한다.
- 숫자가 바뀌는 순간이 흐리게 나오면 단말기만 크게 잡은 1초 클로즈업을 따로 뽑아 끼운다.
- `c2_colleague.png`는 캐비닛 배치다. 나눠서 뽑는 방식을 계속 쓸 거라면 드럼통 배치로 다시 렌더링한다(`bc_start_barrel.json`의 소품 배치에 `c2_colleague.json`의 인물·카메라를 합친다).
- 작업자·괴물·소품의 다른 각도 레퍼런스 이미지는 처음 작업한 PC에만 있다. 필요하면 3장의 방법으로 다시 렌더링한다.
