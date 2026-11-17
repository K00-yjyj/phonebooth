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
| `frames/bc_start_barrel.png` | **메인 클립 시작 프레임.** 달리는 작업자, 거미괴물, 오른쪽 벽 부스, 왼쪽 벽 키패드와 파란 드럼통 |
| `frames/c1_protagonist.png` | **주인공 컷 시작 프레임.** 주인공 복도. 부스 안 주인공, 뒤에 코드 단말기(4827, 타이머 한 칸) |
| `frames/c2_colleague_barrel.png` | 동료 A 복도에서 부스 안 동료 A부터 시작할 때 쓰는 예비 장면샷(메인 클립 뒷부분만 다시 뽑을 때) |
| `frames/c2_colleague.png` | 이전 버전(캐비닛). 쓰지 않는다 |
| `frames/bc_start.png` | 이전 버전(캐비닛). 벽 환풍구에서 나오는 것처럼 나와 쓰지 않는다 |
| `frames/e9c_doors.png` | **콘티 9-C 시작 프레임.** 9-A 카메라. 문턱 안쪽에 웅크린 동료 A, 조작판 옆 주인공, 문 밖 거미괴물 |
| `frames/e9b_chase.png` | **콘티 9-B 시작 프레임.** 엘리베이터 안에서 본 열린 문과 복도, 달려오는 동료 A와 거미괴물 |
| `frames/e9a_dance.png` | **콘티 9-A 시작 프레임.** 탈출 엘리베이터 안에서 춤 자세로 카메라를 보는 주인공, 뒤로 열린 문과 복도 |
| `frames/d_start.png` | **장면 D 시작 프레임.** 동료 A가 ERROR 뜬 키패드 앞, 복도 끝 문에 거미괴물, 붉은 경광 |
| `frames/error_start.png` | **오입력 반응 클립 시작 프레임.** Unity 녹화 5.3초 프레임(1080p). 어깨 너머 동료 A, 표시창 ERROR |
| `frames/keypad_start.png` | **키패드 보정 클립 시작 프레임.** 메인 클립 17.0초 프레임(480p). 키패드 클로즈업, 검지가 4 앞 |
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
| 메인 클립: 동료 A 복도, B+C 한 테이크(24초) | 생성 완료(14:46). 0–17초 사용. 그 뒤 키패드 입력은 버튼 배치가 뒤틀려 보정 클립으로 대체 |
| **오입력 반응: 사이렌 속 얼굴 클로즈업(3초)** | **다음 할 일.** Unity 녹화 프레임을 시작 프레임으로 프롬프트 완성 |
| 키패드 입력(17초 이후) | AI 7초 보정 클립도 실패. **Unity 컷 `Shot_KeypadWrongCode`로 대체**(S15P31E107-623, `docs/development/trailer.md`). 실제 게임 키패드에 4827이 찍히고 ERROR·경보가 난다 |
| 주인공 컷: 4827을 부르고 타이머가 끝남(6초) | 완료. 따로 뽑아 둔 클립을 그대로 쓴다 |
| 6-B+C 한 번에 두 장소(25초), 3클립 나누기 | 실패·폐기(아래 기록) |
| **6-D 괴물의 습격(8초, 한 테이크)** | **다음 할 일.** 장면샷·프롬프트 완성. 거미괴물로 통일(팀 확인 필요) |

콘티 8-A(AED 획득), 8-B(소생) 클립도 Higgsfield 기록에 4초짜리가 하나씩 있다. 완성 여부는 확인하지 않았다.

### 이야기 (확정, 2026-11-17)

장소는 두 곳이고 두 인물은 서로 다른 곳에 있다. **주인공**은 코드 확인 구역(코드 단말기 옆 부스)에서 전화를 거는 쪽. **동료 A**는 착신 부스 복도(부스·키패드·드럼통만 있음)에서 전화를 받고 비밀번호를 입력하는 쪽. 동료 A 복도에는 번호를 보여주는 기기가 없다. 번호를 입력하는 키패드뿐이다.

1. 동료 A 복도. 부스 전화가 첫 프레임부터 울린다. 쫓기는 다른 유저가 거미괴물에게 쫓겨 부스 앞을 지나 화면 밖으로 사라진다.
2. 빈 복도, 벨만 울린다.
3. 드럼통 뚜껑이 열리고 숨어 있던 동료 A가 주변을 살피며 나온다.
4. 부스로 뛰어들어 전화기에 걸린 수화기를 손으로 들어 올려 귀에 댄다. 벨이 멈춘다. "여보세요?"
5. (주인공 컷) 주인공이 코드 단말기 옆 부스에서 "사, 팔, 이, 칠." 말이 끝나는 순간 단말기의 남은 시간 막대가 다 줄어 0이 되고 번호가 다른 숫자로 바뀐다. 주인공은 못 본다.
6. (동료 A 복도) 동료 A가 "사팔이칠, 사팔이칠" 되뇌며 수화기를 놓고 부스에서 나와 키패드로 달려간다.
7. 키패드 클로즈업. 4, 8, 2, 7을 한 자리씩 눌러 표시창에 4827이 찍히고 OK.
8. 이미 바뀐 번호라 오류. 붉은 불, 버저, 사이렌. 동료 A가 굳어서 "어...?" (6-D로 이어짐)

생성 단위: **1~8을 동료 A 복도 한 테이크(메인 클립)로 뽑고, 5의 주인공 컷만 따로 뽑아 편집에서 "여보세요?" 뒤에 끼운다.** 한 프롬프트 안에서 장소를 바꾸면 모델이 두 복도를 하나로 합친다(6장). 메인 클립에는 수화기에서 주인공 목소리가 가늘게 "사, 팔, 이, 칠" 들리게 넣어 컷을 안 끼워도 이야기가 통하게 한다.

### 생성 설정

- 모델: Seedance 2.5, 레퍼런스 모드(omni reference). 한 번에 4~30초.
- 오디오 생성 켜기. 480p 드래프트로 먼저 확인하고 7일 안에 고해상도로 확정할 수 있다.
- 생성 기록에는 프롬프트가 남지 않는다. 쓴 프롬프트는 이 문서에 남긴다.
- 대사는 한국어로 생성한다. 할 말을 따옴표 안에 정확히 적고, 그 외에는 아무 말도 하지 않는다고 적는다(인사말 금지). 발음이 틀린 클립만 편집에서 덮는다.
- 그 장소에 없는 소품은 프롬프트에서 아예 언급하지 않는다. "없다"고 적으면 오히려 생긴다(6장).

### 메인 클립: 동료 A 복도, B+C 한 테이크 (24초)

- 시작 프레임: `frames/bc_start_barrel.png`
- 레퍼런스: `frames/ref_player_front.png`

| 초 | 내용 |
| --- | --- |
| 0–4 | 쫓기는 유저가 카메라 쪽으로 전력 질주, 거미괴물이 바로 뒤에서 추격. 부스를 지나 화면 밖으로 |
| 4–5 | 빈 복도, 벨만 울림 |
| 5–8 | 드럼통 뚜껑이 들리고 동료 A가 주변을 살피며 나옴 |
| 8–11 | 부스로 뛰어들어 전화기에 걸린 수화기를 오른손으로 들어 올려 귀에 댐. 벨 멈춤. "여보세요?" |
| 11–14 | 수화기에서 가는 목소리가 "사, 팔, 이, 칠". 숫자마다 끄덕임 |
| 14–16 | "사팔이칠, 사팔이칠." 수화기를 걸고 부스에서 나와 키패드로 달려감 |
| 16–21 | 키패드 클로즈업. 1초에 한 자리씩 4 → 48 → 482 → 4827, 그 다음 OK |
| 21–24 | 표시창 붉게, 버저, 사이렌. 굳어서 "어...?" 가스마스크로 푸시인 |

```
Action thriller, one continuous 24-second handheld shot, no cuts, in one dark concrete corridor. All spoken lines are in Korean, written below in quotes. The characters say only those lines and nothing else: no greeting, no extra words. No subtitles, no on-screen text.

This corridor contains exactly three things, all visible in the first frame and all staying exactly where they are for the whole shot: on the right wall, a red-lit glass phone booth with a wall phone inside and a handset hanging on it; on the left wall, a green metal keypad box with buttons 1 2 3 / 4 5 6 / 7 8 9 / C 0 OK and a small display above them; and, standing by the left wall, a big blue plastic drum barrel with a lid.

The phone in the booth is already ringing in the very first frame and keeps ringing loudly, without a single pause, until the handset is lifted at 10 seconds.

All repairmen wear the identical uniform from the reference image: white coverall with orange stripes, dark tactical vest, hood, gas mask with amber lenses, black gloves.

0-4s: A repairman sprints straight toward the camera in full panic, arms pumping. The giant spider monster charges right behind him, legs hammering the floor, almost catching him. Keep the monster exactly as large as in the first frame: as tall as the man and much wider. The camera races backward, low and shaking hard, as they blast past the red phone booth and out of frame toward the camera. They are gone for good and never return.

4-5s: The corridor is empty and still. The phone keeps ringing.

5-8s: The camera swings to the blue barrel. Its lid lifts a few centimeters and a repairman's gas mask peeks out from inside. He snaps his head left and right, pushes the lid off, climbs out of the barrel and creeps two careful steps forward, glancing over his shoulder. He was hiding inside the barrel the whole time. Only this one man comes out, and only from the barrel.

8-11s: He sprints across the corridor to the red phone booth, yanks the glass door open and rushes inside. With his right hand he lifts the handset off the wall phone and presses it hard against the side of his gas mask. The ringing stops at that exact moment. Breathing hard, he says: "여보세요?" The camera pushes in to a close-up through the booth glass, lit red.

11-14s: He listens. From the handset comes a thin, distorted man's voice saying slowly in Korean: "사, 팔, 이, 칠." He nods sharply once on each number, four nods.

14-16s: He mutters to himself, "사팔이칠, 사팔이칠.", hangs the handset back on the wall phone, shoves the door open, bursts out of the booth and runs across the corridor to the green keypad box on the left wall. The camera whips after him.

16-21s: Tight close-up, the keypad fills the frame. His gloved index finger presses one button per second, each press clearly visible: he presses 4 and the display shows 4. He presses 8 and the display shows 48. He presses 2 and the display shows 482. He presses 7 and the display shows 4827. Then he presses OK. He touches no other button.

21-24s: The display flashes red, the keypad buzzes harshly, and a loud warning siren starts wailing. A red emergency light pulses over the whole corridor. He jerks his hand back and freezes, staring at the keypad, and says, confused: "어...?" The camera pushes in slowly on his gas mask as the red light sweeps across it. End on his frozen mask.

Look: action-movie handheld camera, fast whip pans and push-ins, high contrast, deep black shadows, red light from the booth, hard white wall lamps, motion blur on fast movement.

Audio, in order: a loud old mechanical telephone bell, a real metal bell, not a siren, ringing continuously from 0s to 10s under everything. Pounding boots, a muffled scream through a gas mask and heavy skittering legs in the first four seconds. A plastic barrel lid scraping, cautious footsteps, running boots, the booth door banging, the handset lifted and the bell cutting off, heavy breathing, "여보세요?" muffled by the gas mask. A thin distorted voice through the handset: "사, 팔, 이, 칠." Muttered "사팔이칠, 사팔이칠.", the handset hung up, the door banging, running boots. Four hard button clicks one second apart, then a confirm beep. A harsh error buzz and a wailing warning siren to the end, with a confused "어...?" under it. No other speech, no music.
```

### 키패드 보정 클립: 메인 클립 17초 이후 대체 (7초, 실패)

메인 클립(2026-11-17 14:46 생성, 24초)은 17초까지 좋고, 그 뒤 키패드 입력에서 버튼 배치가 뒤틀린다(1 8 3 …). 17초 프레임을 시작 프레임으로 잡아 아래 프롬프트로 뒷부분만 다시 뽑았지만 역시 숫자를 제대로 치지 못했다. 작은 글자·단계별 상태·손가락 접촉은 영상 모델이 가장 못하는 조합이라, 키패드 입력은 Unity 트레일러 컷 `Shot_KeypadWrongCode`(실제 게임 키패드, 1080p 녹화)로 바꿨다. 편집에서 메인 클립 0–17초 뒤에 Unity 컷을 붙인다. 아래는 기록용이다.

- 시작 프레임: `frames/keypad_start.png` (메인 클립 17.0초 프레임. 키패드 클로즈업, 오른손 검지가 4 앞)
- 레퍼런스: `frames/ref_player_front.png`

| 초 | 내용 |
| --- | --- |
| 0–5 | 1초에 한 자리씩 4, 8, 2, 7을 누르고 표시창이 4 → 48 → 482 → 4827로 쌓임. 5초째 OK |
| 5–7 | 표시창 붉게, 버저, 사이렌, 붉은 불. 굳어서 "어...?" 가스마스크로 푸시인 |

```
Tense thriller, one continuous 7-second handheld shot, no cuts. Continue exactly from the first frame: a tight close-up of the green metal keypad box on a concrete wall, and the repairman in the gas mask standing at it with his right hand raised, index finger pointing at the buttons. He is the only character. The only spoken line is in Korean, written below in quotes; he says nothing else, no other words. No subtitles, no on-screen text.

The keypad is a fixed physical object and must stay exactly as in the first frame for the whole shot: the same box, the same button grid in the same order, 1 2 3 on the top row, 4 5 6 on the second row, 7 8 9 on the third row, C 0 OK on the bottom row, with the small dark display above the buttons. The buttons never move, never change their numbers and never rearrange. The camera holds the close-up steady with only a slight handheld drift.

0-1s: His gloved index finger presses the 4 button on the left of the second row. A hard click. The display lights up and shows 4.

1-2s: His finger moves to the 8 button in the middle of the third row and presses it. A hard click. The display shows 48.

2-3s: His finger moves to the 2 button in the middle of the top row and presses it. A hard click. The display shows 482.

3-4s: His finger moves to the 7 button on the left of the third row and presses it. A hard click. The display shows 4827.

4-5s: His finger moves to the OK button at the bottom right and presses it. A confirm beep. The display still shows 4827. He touches no other button at any time.

5-7s: The display flashes red, the keypad buzzes harshly, and a loud warning siren starts wailing. A red emergency light pulses over the wall and his mask. He jerks his hand back and freezes, staring at the keypad, and says, confused: "어...?" The camera pushes in slowly on his gas mask as the red light sweeps across it. End on his frozen mask.

Look: high contrast, deep black shadows, hard white wall lamp, then pulsing red emergency light; handheld camera, shallow depth of field on the keypad.

Audio, in order: quiet room tone and heavy breathing through a gas mask, five hard button clicks one second apart, a confirm beep on the fifth, then a harsh error buzz and a wailing warning siren to the end, with a confused "어...?" muffled by the gas mask under it. No other speech, no music.
```

### 오입력 반응 클립: 사이렌 속 얼굴 클로즈업 (3초)

Unity 키패드 컷(ERROR가 뜬 순간) 뒤에 붙이는 AI 클립. 동료 A가 굳은 채 "어...?" 하고, 붉은 경광 속에서 가스마스크로 밀고 들어간다.

- 시작 프레임: `frames/error_start.png` (Unity 녹화 `Shot_KeypadWrongCode.mp4` 5.3초 프레임. 어깨 너머 동료 A, 표시창 ERROR)
- 레퍼런스: `frames/ref_player_front.png`
- 편집: Unity 키패드 컷을 ERROR가 뜨고 0.5초쯤에서 자르고 이 클립을 붙인다. 사이렌 소리는 Unity 컷의 경보를 이어서 깔면 끊김이 없다.

| 초 | 내용 |
| --- | --- |
| 0–1 | 첫 프레임 그대로. 표시창 ERROR가 붉게 깜빡이고 복도에 붉은 경광이 돌기 시작. 동료 A는 키패드를 본 채 굳음 |
| 1–2 | 카메라가 빠르게 밀고 들어가며 동료 A가 고개를 천천히 카메라 쪽으로 돌림. "어...?" |
| 2–3 | 가스마스크 렌즈가 화면을 채우는 타이트 클로즈업. 붉은 빛이 렌즈를 쓸고 지나가고 그대로 멈춤 |

```
Tense horror thriller, one continuous 3-second handheld shot, no cuts. Continue exactly from the first frame: over the shoulder of a repairman in a hooded gas mask, standing at a green keypad box on a concrete wall whose small display reads ERROR in red. He is the only character. The only spoken line is in Korean, written below in quotes; he says nothing else, no other words. No subtitles, no on-screen text.

0-1s: Everything stays as in the first frame. The ERROR display flashes red and a red emergency light starts pulsing across the wall, the keypad and his mask. He is frozen, staring at the keypad, shoulders tense.

1-2s: The camera pushes in fast toward his face. He slowly turns his head toward the camera, stunned, and says quietly, confused: "어...?"

2-3s: Tight close-up, his gas mask fills the frame: the two round amber lenses, the breathing filter, the hood. A sweep of red emergency light slides across the lenses. He stays completely still. Hold on his mask until the end.

The keypad, the wall and his uniform stay exactly as in the first frame. The mask never comes off and his face is never shown without it.

Look: high contrast, deep black shadows, pulsing red emergency light, handheld camera with a fast push-in that settles into a steady close-up, shallow depth of field on the mask.

Audio: a wailing warning siren from the first frame to the end, under it a harsh electronic error buzz at the start, heavy breathing through a gas mask, and the quiet Korean "어...?". No other speech, no music.
```

### 장면 D: 괴물의 습격 (8초, 한 테이크)

오입력 반응 클립(얼굴 클로즈업) 뒤에 붙는다. 동료 A 복도(부스·키패드·드럼통)에서 거미괴물이 복도 끝 문에서 달려와 동료 A를 덮치고 암전. 콘티의 "스토커가 나타남"은 B에서 거미괴물로 정했으므로 거미괴물로 통일했다(팀 확인 필요). 게임 점프스케어와 똑같을 필요는 없고 비슷한 느낌이면 된다.

- 시작 프레임: `frames/d_start.png` (동료 A가 ERROR 뜬 키패드 앞에 서 있고, 복도 끝 문에 거미괴물. 붉은 경광)
- 레퍼런스: `frames/ref_player_front.png`, `frames/ref_spider_front.png`
- 편집: 오입력 반응 클립(얼굴 클로즈업) → 이 클립. 사이렌은 이어서 깔고, 암전 순간 끊는다. 바로 콘티 7 인터뷰.

| 초 | 내용 |
| --- | --- |
| 0–2 | 첫 프레임 그대로. 사이렌, 붉은 경광. 동료 A는 ERROR만 봄. 복도 끝 문에 선 거미괴물이 몸을 낮추고 고개를 든다 |
| 2–5 | 거미괴물이 복도를 전력으로 달려온다. 다리가 바닥을 두드리고 경광이 등을 쓸고 지나감. 동료 A가 소리에 돌아본다 |
| 5–7 | 동료 A 바로 앞까지 와서 멈칫, 머리를 치켜들고 입을 벌린다. 동료 A가 뒷걸음질하다 벽에 막힘. 비명 |
| 7–8 | 괴물이 동료 A와 카메라 쪽으로 덮친다. 얼굴이 화면을 채우는 순간 암전. 사이렌도 뚝 끊김 |

```
Horror thriller, one continuous 8-second handheld shot, no cuts, in one dark concrete corridor lit by a pulsing red emergency light. No spoken dialogue, no subtitles, no on-screen text.

Start exactly from the first frame: on the left, a repairman in a hooded gas mask stands at a green keypad box whose display reads ERROR in red. Two blue plastic barrels stand further down the corridor. On the right edge is a red-lit glass phone booth. At the far end of the corridor, in a dark doorway, stands a giant spider monster with a pale skull-like face and long jointed legs. Keep the monster exactly as large as in the first frame: as tall as the man and much wider than him. These are the only two characters. Nobody else appears.

0-2s: Everything holds as in the first frame. The red emergency light pulses over the walls. The repairman stays frozen, staring at the ERROR display, his back to the corridor. At the far doorway the spider monster lowers its body and raises its head toward him.

2-5s: The spider monster charges down the corridor straight at him at full speed, legs hammering the concrete floor, passing the barrels, the red light sweeping across its back. The camera holds low and wide, shaking slightly. At 4 seconds the repairman hears it and spins around, pressing his back against the keypad wall.

5-7s: The monster stops one step in front of him, rears up, lifts its pale face level with his mask and opens its mouth wide. He stumbles sideways along the wall, one hand up, and screams, muffled through the gas mask.

7-8s: The monster lunges at him and toward the camera in one violent motion. Its face fills the whole frame and the screen cuts to black. The last half second is pure black.

The keypad, the barrels, the phone booth and the corridor stay exactly where they are in the first frame. The monster never changes shape or size.

Look: high contrast, deep black shadows, pulsing red emergency light, hard white wall lamps, handheld camera, heavy motion blur on the charging monster.

Audio: a wailing warning siren from the first frame until the cut to black, then silence. Under it: a low wet clicking from the monster at the start, then heavy skittering legs hammering the floor and getting louder, a muffled human scream through a gas mask, and one deafening monster shriek on the lunge that cuts off with the black. No dialogue, no music.
```

### 주인공 컷: 4827을 부르고 타이머가 끝남 (6초)

완료. 따로 뽑아 둔 클립을 그대로 쓰고, 편집에서 메인 클립의 "여보세요?"(11초) 뒤에 끼운다. 아래 프롬프트는 다시 뽑아야 할 때만 쓴다.

- 시작 프레임: `frames/c1_protagonist.png`
- 레퍼런스: `frames/ref_player_front.png`

| 초 | 내용 |
| --- | --- |
| 0–4 | 부스 안 주인공이 수화기에 대고 또박또박 "사, 팔, 이, 칠." 뒤 단말기에 4827, 그 아래 남은 시간 막대가 줄어드는 중이고 마지막 한 칸만 남음 |
| 4–6 | 말이 끝나는 순간 남은 시간이 0이 되어 막대가 다 꺼지고 숫자가 바뀜. 주인공은 못 보고 수화기를 놓음. 카메라가 단말기로 밀고 들어감 |

```
Tense thriller, one continuous 6-second handheld shot, no cuts. The repairman in the phone booth is the only character. The only spoken line is in Korean, written below in quotes; he says nothing else, no greeting, no extra words. No subtitles, no on-screen text.

0-4s: Inside the red-lit phone booth, the repairman holds the phone handset to the side of his gas mask and reads four digits into it, clearly and steadily at a normal pace: "사, 팔, 이, 칠." He looks straight ahead, never behind him. Behind him on the wall, the code machine shows 4827 in red digits. Under the number is a countdown timer bar that is draining: almost all of it is already dark and only the last red segment is still lit, about to run out. The bar never fills up, it only drains. The camera slowly pushes in.

4-6s: The moment he finishes the last digit, the countdown runs out: the last red segment goes dark, the bar is completely empty, and the digits on the machine flicker and change to a different four-digit number. He does not notice. He calmly hangs up the handset. The camera racks focus from him to the machine and pushes in until the changed number and the empty timer bar fill the frame.

The booth, the code machine and the corridor stay exactly as in the first frame. The number on the machine stays 4827 until the countdown runs out, and changes only once.

Look: high contrast, deep black shadows, red light inside the booth, hard white wall lamp, handheld camera.

Audio: a male voice muffled by a gas mask calmly saying "사, 팔, 이, 칠." in Korean, quiet room tone, a soft electronic click when the countdown runs out and the number changes, the handset being hung up. No other speech, no music.
```

### 실패한 시도 (기록용)

- **두 장소 25초 한 번에 (2026-11-17).** `bc_start_barrel.png` + 레퍼런스 2장(`ref_player_front.png`, `c1_protagonist.png`). 드럼통에서 나오기, 숫자 변화, 키패드, 사이렌은 됐지만 두 번째 장소가 레퍼런스로만 있어서 모델이 두 복도를 하나로 합쳤다. 첫 복도 부스 옆에 코드 단말기를 지어내고 `HARD CUT` 없이 같은 부스에서 숫자를 불렀다. 시작에 "안녕하십니까" 같은 정해지지 않은 음성이 들어갔고, 키패드에서 4827을 치지 않았다.
- **3클립 나누기, 클립 1 (11초).** 프롬프트에 "이 복도에는 코드 단말기가 없다"고 적었더니 오히려 부스 옆에 단말기가 생겼다. 부정문이 그 물건을 소환한다. 수화기도 들지 않았다. "수화기를 든다"만 적고 어느 손으로 어디서 들어 올리는지 적지 않았다.

## 5. 프롬프트의 틀

모든 프롬프트가 같은 순서를 따른다. 새 장면도 이 순서로 쓴다.

1. **장르, 길이, 컷 구조** 한 줄. 예: `Action thriller, one continuous 11-second shot, no cuts.`
2. **처음부터 끝까지 유지되는 상태.** 예: 벨이 첫 프레임부터 울린다.
3. **인물 외형** 한 문단. 전원 같은 유니폼이라고 쓰고 레퍼런스를 가리킨다.
4. **초 구간별 행동.** 구간마다 인물의 행동, 감정, 카메라 움직임을 함께 쓴다. 장소가 바뀌면 프롬프트 안에서 `HARD CUT.`을 쓰지 말고 클립을 나눈다.
5. **고정 문장.** 누가 다시 나오지 않는지, 어떤 소품이 첫 프레임 그대로인지. 그 장소에 있는 것만 열거한다. 없는 것은 언급하지 않는다.
6. **Look.** 명암, 조명 색, 카메라 질감.
7. **Audio.** 소리를 시간 순서대로. 벨의 시작·끝 초를 적고, 사이렌이 아니라고 적는다. `No music.`으로 끝낸다.

프롬프트 본문은 영어로 쓰고, 대사만 한글로 따옴표 안에 넣는다. 대사 뒤에 "He says nothing else: no greeting, no other words."를 붙여 정해진 말 외의 음성을 막는다.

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
| 25초 한 번에 뽑자 첫 복도 부스 옆에 코드 단말기가 생기고 장면이 안 바뀜 | 두 번째 장소가 시작 프레임이 아니라 레퍼런스로만 있어 모델이 두 복도를 하나로 합침. `HARD CUT` 무시 | 장소가 바뀌면 클립을 나눈다. 장소마다 자기 시작 프레임으로 뽑고 편집에서 잇는다 |
| "코드 단말기가 없다"고 적자 부스 옆에 단말기가 생김 | 부정문이 그 물건을 소환함 | 없는 물건은 아예 언급하지 않는다. 그 장소에 있는 것만 "정확히 이 세 가지"로 열거한다 |
| 키패드 입력 중 버튼 배치가 뒤틀림(1 8 3 …) | 24초 테이크 끝부분이라 소품이 변형됨. 버튼 위치를 안 적음 | 키패드만 따로 짧게 뽑는다. 버튼 행 배치와 각 숫자의 위치를 적고 "버튼은 움직이지도 바뀌지도 않는다"를 적는다 |
| 전화를 받는데 수화기를 들지 않음 | "수화기를 든다"만 적음 | 어느 손으로, 어디에 걸린 수화기를 들어 올려 어디에 대는지 동작을 적는다 |
| 시작에 "안녕하십니까" 같은 정해지지 않은 한국어 음성 | 대사가 있다고만 알고 모델이 인사말을 지어냄 | 대사는 정확한 문장으로 적고 "그 외에는 아무 말도 하지 않는다, 인사말 없음"을 붙인다. 대사가 있는 시점도 적는다 |
| 키패드에서 4827을 치지 않음 | "4, 8, 2, 7을 빠르게 누른다"로 뭉뚱그림 | 한 자리에 1초씩, 어느 버튼을 누르고 표시창에 무엇이 쌓이는지(4 → 48 → 482 → 4827) 순서대로 적는다. 키패드 배치도 적는다 |
| 타이머가 차오르는 것처럼 보일 우려 | "마지막 한 칸"만 적어 방향이 없음 | 남은 시간이 줄어드는 카운트다운 막대라고 적고, 채워지지 않고 비워질 뿐이라고 적는다 |

## 7. 남은 일

- **Unity `Trailer.unity`에서 `Shot_KeypadWrongCode`만 켜고 Recorder로 녹화한다**(`docs/development/trailer.md` 실행 방법). "어...?" 대사는 편집에서 얹는다.
- **오입력 반응 클립(3초)을 4장의 프롬프트로 생성하고 확인한다.** 마스크를 벗지 않는지, "어...?"만 말하는지, 붉은 경광이 도는지.
- **장면 D(8초)를 4장의 프롬프트로 생성하고 확인한다.** 괴물 크기가 첫 프레임 그대로인지, 사람이 둘로 늘지 않는지, 덮치는 순간 암전되는지.
- **콘티 9-A(10초)·9-C(6초)를 8장의 프롬프트로 생성하고 확인한다.** 9-B(8초)는 생성 완료. 편집: 9-A ↔ 9-B 교차 → 9-C → 콘티 10.
- 편집: 메인 클립 0–11초 → 주인공 컷 6초 → 메인 클립 14–17초 → Unity 키패드 컷(ERROR 뒤 0.5초까지) → 오입력 반응 클립 3초. 11–14초(수화기 목소리)는 필요하면 버린다.
- 6-D의 괴물을 거미괴물로 통일한 것을 팀에 확인한다(콘티에는 스토커·거미가 섞여 있음).
- 6-A 영상의 부스는 모델이 그린 영국식 "TELEPHONE" 부스다. 게임의 실제 부스는 유리로 된 "PHONE" 부스이고 B·C 장면샷은 실제 부스다. 통일하려면 6-A를 실제 부스 장면샷으로 다시 뽑아야 한다.
- 숫자가 바뀌는 순간이 흐리게 나오면 단말기만 크게 잡은 1초 클로즈업을 따로 뽑아 끼운다.
- 작업자·괴물·소품의 다른 각도 레퍼런스 이미지는 처음 작업한 PC에만 있다. 필요하면 3장의 방법으로 다시 렌더링한다.

## 8. 콘티 9: 탈출구에서의 극단적인 대비

콘티 9는 세 덩어리다. A 주인공이 탈출 엘리베이터에서 느긋하게 춤, B 소생된 동료 A가 거미괴물에게 쫓겨 탈출구로 질주, C 둘을 교차 편집하다 동료 A가 가까스로 타고 주인공이 버튼을 누름("이번엔 아슬아슬했네."). 교차 편집은 편집 프로그램에서 하므로 A와 B는 각각 길게 뽑아 둔다.

### 9-A: 주인공의 춤 (10초, 한 테이크)

장소는 탈출 엘리베이터(게임 `ElevatorEntry_A`, 6 m 방 안의 엘리베이터 칸, 문이 열린 채 복도로 이어짐). 주인공은 게임 감정 표현 `Dance`(Mixamo Dancing) 동작을 춘다. 편집에서 B와 번갈아 끼우므로 10초 내내 춤만 추게 뽑는다. 카메라는 엘리베이터 안 뒤쪽 구석에서 주인공을 보고, 열린 문 너머 복도가 뒤에 보인다(동료 A가 거기서 달려 들어온다).

- 시작 프레임: `frames/e9a_dance.png` (주인공이 춤 자세로 카메라를 보고 서 있고, 뒤로 열린 엘리베이터 문과 복도)
- 레퍼런스: `frames/ref_player_front.png`
- 음악: 생성하지 않는다. 편집에서 경쾌한 전자음악을 얹고, B 컷으로 넘어갈 때 끊는다(콘티 연출).

| 초 | 내용 |
| --- | --- |
| 0–3 | 첫 프레임 자세에서 바로 춤. 어깨를 흔들고 발을 좌우로 미끄러뜨림. 느긋하고 신남 |
| 3–6 | 한 바퀴 돌며 손가락으로 허공을 찌르는 디스코 동작. 카메라가 천천히 밀고 들어감 |
| 6–10 | 엉덩이를 흔들며 열린 문 쪽을 한 번 힐끗 보고(아무도 없음) 다시 춤. 마지막은 양팔을 벌린 포즈 |

```
Comedy beat inside a horror game, one continuous 10-second handheld shot, no cuts. Inside a small concrete elevator car with its metal doors open onto a dim corridor behind. No spoken dialogue, no subtitles, no on-screen text.

Start exactly from the first frame: a repairman in a white coverall with orange stripes, dark tactical vest, hood and gas mask with amber lenses stands in the middle of the elevator car facing the camera, already mid-dance. He is the only character. Nobody else appears and nobody comes through the door.

0-3s: He keeps dancing right away, loose and happy: shoulders bouncing, feet sliding side to side, head bobbing to a beat only he can hear. Relaxed, playful, completely unbothered.

3-6s: He spins once on the spot and does a classic disco point, one arm stabbing up to the corner, then the other. The camera slowly pushes in a little, still handheld.

6-10s: He sways his hips, glances once over his shoulder at the open door and the empty corridor, sees nothing, shrugs and goes right back to dancing. He ends with both arms spread wide in a proud pose, still bouncing.

The elevator car, its open doors, the control panel and the corridor behind him stay exactly as in the first frame. His gas mask stays on the whole time.

Look: warm ceiling light inside the elevator, cooler blue-grey corridor behind, high contrast, handheld camera with small natural movement.

Audio: only the room: his boots scuffing and squeaking on the metal floor, cloth rustling, muffled happy humming through the gas mask. No music, no dialogue.
```

확인할 것: 사람이 한 명인지(문으로 아무도 안 들어오는지), 마스크를 벗지 않는지, 춤이 10초 내내 이어지는지. 전자음악은 편집에서 얹는다.

### 9-B: 동료 A의 질주 (8초, 한 테이크)

소생된 동료 A가 거미괴물에게 쫓겨 탈출 엘리베이터로 전력으로 달린다. 카메라는 실제 게임 엘리베이터 칸(`ElevatorEntry_A`) 안에서 열린 문 너머 복도를 보고, 둘이 문을 향해 달려온다. 탈출구가 우리 에셋 그대로 보이고 9-A·9-C와 같은 장소다. 편집에서 9-A 춤과 번갈아 끼우므로 처음부터 끝까지 달리기만 뽑는다. 9-C(엘리베이터 도착)는 따로 뽑는다.

- 시작 프레임: `frames/e9b_chase.png` (엘리베이터 안에서 본 열린 문과 복도, 문을 향해 달려오는 동료 A, 바로 뒤 거미괴물)
- 레퍼런스: `frames/ref_player_front.png`, `frames/ref_spider_front.png`
- 편집: 9-A 춤 ↔ 9-B 질주 교차. 9-A에는 전자음악, 9-B에는 발소리·괴물 소리만. 컷이 바뀔 때마다 소리도 같이 바뀐다.

| 초 | 내용 |
| --- | --- |
| 0–2 | 동료 A가 어깨 너머를 돌아보며 달림. 괴물이 2~3 m 뒤에서 다리를 두드리며 따라붙음 |
| 2–5 | 정면 전력 질주. 카메라가 뒤로 물러나며 받고, 괴물이 조금씩 거리를 좁힘 |
| 5–7 | 동료 A가 비틀, 벽을 짚고 다시 달림. 괴물 다리가 발뒤꿈치 바로 뒤까지 |
| 7–8 | 동료 A가 엘리베이터 문턱을 넘어 카메라 옆으로 뛰어들어 화면 밖으로. 괴물은 문 바로 앞까지 |

```
Action horror, one continuous 8-second handheld shot, no cuts. The camera is inside a small concrete elevator car, looking out through its open metal doors down a long dark concrete corridor with hard white wall lamps. No spoken dialogue, no subtitles, no on-screen text.

Start exactly from the first frame: far down the corridor, a repairman in a white coverall with orange stripes, dark tactical vest, hood and gas mask with amber lenses sprints down the corridor straight toward the camera. Right behind him charges a giant spider monster with a pale skull-like face and long jointed legs. Keep the monster exactly as large as in the first frame: as tall as the man and much wider than him. These are the only two characters. Nobody else appears.

0-2s: He runs flat out, glancing back over his shoulder in panic, arms pumping. The monster hammers after him two or three meters behind, legs clattering on the concrete.

2-5s: Full sprint straight at the elevator doors and the camera. The camera holds inside the car, shaking hard, the door frame and the control panel staying at the edges of the frame. The monster closes the gap step by step.

5-7s: He stumbles, slaps one hand against the wall to catch himself and keeps running without slowing. The monster's front legs reach almost to his heels.

7-8s: He dives through the elevator doorway, blasts past the camera and out of frame. The monster reaches the doorway right behind him, its pale face and front legs filling the open doors as the shot ends.

The elevator car, its open doors, the control panel, the corridor and its lamps stay exactly as in the first frame. The monster never changes shape or size.

Look: high contrast, deep black shadows, hard white wall lamps, a faint red glow behind the monster, handheld camera held inside the elevator, heavy motion blur on fast movement.

Audio: pounding boots, ragged panicked breathing through a gas mask, heavy skittering legs hammering the floor and getting louder, one wet monster shriek near the end, then boots slamming onto the metal elevator floor as he passes the camera. No music, no dialogue.
```

확인할 것: 괴물 크기가 첫 프레임 그대로인지, 사람이 한 명인지, 엘리베이터 문·조작판이 첫 프레임 그대로인지.

### 9-C: 가까스로 도착, 문이 닫힘 (6초, 한 테이크)

질주 컷(9-B) 끝에서 이어진다. 동료 A가 막 뛰어들어 문턱 안쪽에 웅크려 있고, 주인공은 조작판 옆에서 아직 춤 자세, 문 밖에 거미괴물. 주인공이 버튼을 눌러 문이 닫히고 괴물 다리가 문틈에 끼었다 빠진다. 카메라는 휩팬·크래시 줌·더치 앵글로 역동적으로 움직이고, 시작은 검은 화면에서 빠르게 밝아지고 끝은 검게 페이드 아웃한다(콘티 10 인터뷰로 넘어가는 이음새).

- 시작 프레임: `frames/e9c_doors.png` (9-A와 같은 카메라. 문턱 안쪽에 웅크린 동료 A, 조작판 옆 춤 자세 주인공, 문 밖 거미괴물)
- 레퍼런스: `frames/ref_player_front.png`, `frames/ref_spider_front.png`
- 편집: 9-B 질주 끝(동료 A가 카메라 옆으로 뛰어듦) 바로 뒤. 전자음악은 버튼 누르는 순간 끊는다. 끝의 페이드 아웃을 콘티 10 인터뷰의 페이드 인에 겹친다.

| 초 | 내용 |
| --- | --- |
| 0–0.5 | 검은 화면에서 첫 프레임으로 빠르게 밝아짐. 주인공이 춤을 뚝 멈추고 바닥의 동료 A를 봄 |
| 0.5–1.5 | 카메라가 거미괴물 쪽으로 크래시 줌. 괴물이 몸을 낮추고 문 안으로 머리를 들이밂. 다시 휩팬으로 주인공 |
| 1.5–2.5 | 주인공이 조작판으로 한 걸음 가 버튼을 주먹으로 내리침. 카메라가 손에 바짝 붙었다가 문으로 휙 |
| 2.5–4 | 양쪽 문이 미끄러져 닫히고 괴물 앞다리 둘이 문틈으로 들어와 긁다가 빠짐. 문이 쾅. 더치 앵글로 흔들림 |
| 4–6 | 카메라가 천천히 수평으로 돌아오며 주인공 가슴 위로 밀고 들어감. 어깨 으쓱, "이번엔 아슬아슬했네." 바닥의 동료 A가 헐떡임. 1초에 걸쳐 검게 페이드 아웃 |

```
Action horror comedy, one continuous 6-second shot, no cuts, inside a small concrete elevator car with metal sliding doors open onto a dark corridor. The only spoken line is in Korean, written below in quotes; nobody says anything else. No subtitles, no on-screen text.

Start exactly from the first frame: a repairman in a white coverall with orange stripes, dark tactical vest, hood and gas mask with amber lenses stands by the control panel next to the doors, frozen mid-dance. A second repairman in the identical uniform crouches on the floor just inside the doorway, having just dived in. Outside the open doors, right at the threshold, a giant spider monster with a pale skull-like face and long jointed legs lowers its body, glowing red. Keep the monster exactly as large as in the first frame. These are the only three characters.

0-0.5s: The image snaps in from black in a fast fade. The dancing repairman stops dead and looks down at the one on the floor.

0.5-1.5s: Crash zoom toward the monster as it shoves its head into the doorway, mouth opening. Then a hard whip pan back to the standing repairman.

1.5-2.5s: He takes one step to the control panel on the wall beside the doors and slams the button with his fist. The camera rushes in tight on his glove hitting the button, then whips to the doors.

2.5-4s: The two metal door panels slide shut from both sides. The monster jams two front legs through the narrowing gap, scraping at the floor, then yanks them back as the doors bang closed. The camera tilts into a dutch angle and shakes with the impact.

4-6s: The camera slowly levels out and pushes in to a medium close-up of the standing repairman. He shrugs, relaxed, and says in Korean: "이번엔 아슬아슬했네." On the floor the other repairman gasps for breath. The image fades to black over the last second.

The elevator car, the control panel and the door frame stay exactly as in the first frame. The masks never come off. Nobody else appears.

Look: warm ceiling light inside the elevator, red glow from the monster through the doors until they close, high contrast, aggressive handheld camera with crash zooms, whip pans and a dutch angle, motion blur on every fast move. Opens from black, ends on black.

Audio: a wet monster shriek at the start, a heavy button thunk, metal doors grinding shut, claws scraping on metal, a loud bang as the doors close and the shriek cut off, then a low elevator hum starting up, ragged breathing from the floor, and the calm Korean line through a gas mask. No music.
```

확인할 것: 사람이 둘인지(셋으로 늘지 않는지), 문이 양쪽에서 미끄러져 닫히는지, 괴물 다리가 끼었다 빠지는지, 대사가 정해진 말만 나오는지, 마지막이 검게 끝나는지.

