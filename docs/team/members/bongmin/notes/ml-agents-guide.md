# ML-Agents로 괴물 훈련시키기: 혼자 하는 순서

개인 학습 노트. 2026-10-22 공 굴리기 예제(S15P31E107-263)를 직접 돌린 뒤 정리했다. 명령과 파일 위치는 `tools/monster-ai/README.md`, 설계는 `docs/development/monster-learning.md`가 기준이다.

## 전체 그림: 연습장, 선수, 코치

Unity 씬이 연습장, 괴물이 선수, 서버의 Python 프로그램(`mlagents-learn`)이 코치다.
선수는 연습장에서 보고(관측), 움직이고(행동), 점수를 받는다(보상). 코치는 점수를 보고 선수 머리(신경망)를 조금씩 고친다.
수십만 번 반복하면 선수가 요령을 익히고, 코치는 그 머리를 파일(`.onnx`) 하나로 저장한다. 게임은 그 파일만 들고 가면 코치 없이 선수가 똑같이 움직인다.

작업은 늘 4단계다. 연습장 만들기 → 코치에게 보내기 → 훈련 → 머리 파일 가져오기.

## 1단계: 연습장 만들기 (Unity)

선수에게 가르칠 다섯 가지를 `Agent` 클래스에 적는다. `Scripts/Monster/Learning/PipelineTestAgent.cs`가 가장 짧은 예시다.

| 함수 | 뜻 |
| --- | --- |
| `OnEpisodeBegin` | 한 판 시작할 때 뭘 리셋할지. 무작위를 안 주면 한 배치만 외운다 |
| `CollectObservations` | 선수가 볼 수 있는 것. `AddObservation` 호출 개수 합이 Behavior Parameters의 Space Size와 같아야 한다 |
| `OnActionReceived` | 받은 지시를 움직임으로 바꾸고 점수를 준다 |
| `AddReward` / `SetReward` / `EndEpisode` | 점수와 한 판의 끝 |
| `Heuristic` | 키보드로 선수를 직접 조종. 훈련 전 연습장 점검용 |

결정 주기: 매 프레임이면 `DecisionRequester` 컴포넌트, 사건이 있을 때만이면 코드에서 `RequestDecision()`. 공은 전자, 괴물 방 선택은 후자. `MaxStep`은 한 판 최대 결정 수(0이면 무제한).

볼 수 있는 것 정할 때 규칙:

- 실제 게임에서 괴물이 알 수 없는 값(플레이어 좌표)은 넣지 않는다. 연습 땐 잘하고 게임에선 치트가 된다. 점수 계산에는 써도 된다.
- 전부 0~1 사이로 바꿔 넣는다(거리 ÷ 최대 거리). 코치가 숫자 크기에 헷갈리지 않는다.
- 개수가 변하는 것(방 수)은 고정 칸으로 자른다. 입력 길이는 고정이다.
- 이산 행동에서 고를 수 없는 번호는 `WriteDiscreteActionMask`로 막는다. 안 막으면 빈 번호가 나쁘다는 걸 배우느라 시간을 버린다.

점수는 "큰 상 하나 + 작은 힌트 몇 개":

- 공: 도달 +1(큰 상), 한 발짝마다 -1/500(빨리 가라), 떨어지면 -1(하지 마).
- 힌트 없이 큰 상만 있으면 우연히 성공하기 전까지 아무것도 못 배운다(희소 보상).
- 점수를 쉽게 따는 꼼수가 있으면 선수는 꼭 그걸 찾는다(reward hacking). 괴물이 전화부스 방만 도는 식. "같은 방 반복하면 감점" 같은 걸 넣는다.
- 한 판 총점이 대략 -1~+3 안에 들게 맞추면 무난하다.

코치 없이 먼저 테스트: Behavior Type을 Heuristic Only로 두고 Play. 여기서 이상하면 연습장이 잘못된 것이다.

## 2단계: 코치에게 보내기 (빌드와 업로드)

- 서버엔 Unity가 없으니 연습장을 실행 파일로 굽는다. Linux Dedicated Server 빌드는 화면 없이 도는 버전이라 가볍다. `Tools > Monster AI > Build …` 뒤 로그에 Succeeded.
- 빌드 뒤 활성 플랫폼이 되돌아가는지, `Packages/manifest.json`에 툴체인 패키지가 들어가지 않았는지 확인한다(README의 "빌드할 때 생기는 변경").
- zip으로 올려 `~/monster-ai/builds/<run-id>/`에 풀고 `chmod +x *.x86_64`. Windows가 만든 zip엔 실행 권한이 없어서, 빼먹으면 코치가 "연습장을 못 열겠다"며 바로 멈춘다.

## 3단계: 훈련 (서버)

서버에 들어가서 먼저 하는 세 줄:

```sh
source /opt/tljh/user/bin/activate ~/envs/mlagents   # 이 터미널에서 우리 팀 Python을 써라. 프롬프트 앞 (mlagents)가 증거
nvidia-smi                                           # GPU가 보이나. 팀은 1번만 쓰고, 프로그램 안에서는 cuda:0으로 보인다
tmux new -s monster                                  # 브라우저를 닫아도 훈련이 안 죽는 방. 다시 들어갈 땐 tmux attach -t monster
```

설정 파일(yaml)은 코치의 성격표다. 처음엔 둘만 본다.

| 항목 | 뜻 |
| --- | --- |
| `max_steps` | 총 몇 번 연습할지. 공은 10만 |
| `learning_rate` | 한 번에 머리를 얼마나 고칠지. 3e-4가 표준, 불안정하면 줄인다 |
| `batch_size` / `buffer_size` | 한 번 갱신에 쓰는 결정 수 / 갱신 전에 모을 결정 수(batch의 10~20배) |
| `beta` | 탐험 성향. 크면 무작위 행동을 오래 유지 |
| `epsilon` | 한 번에 정책이 바뀔 수 있는 한도. 0.2 표준 |
| `gamma` | 먼 미래 보상을 얼마나 쳐주나. 0.99면 수백 스텝 뒤도 본다 |
| `time_horizon` | 보상을 몇 스텝까지 묶어 보나 |
| `hidden_units` / `num_layers` | 신경망 크기. 128 × 2면 작고 충분 |
| `summary_freq` | 로그 간격 |

훈련 시작은 한 줄:

```sh
mlagents-learn configs/x.yaml --env=builds/x-v001/X.x86_64 --run-id=x-v001 --no-graphics --num-envs=8 --torch-device cuda:0
```

| 옵션 | 뜻 |
| --- | --- |
| `--env` | 연습장 실행 파일 |
| `--run-id` | 결과 폴더 이름. 겹치면 에러. 이어 하려면 `--resume`, 이전 머리에서 시작하려면 `--initialize-from=이전id` |
| `--num-envs=8` | 연습장 8개를 동시에 돌려 8배 빨리 데이터를 모은다. 공용 서버라 8~16 |
| `--no-graphics` | 화면 없이 |
| `--torch-device cuda:0` | 머리 계산을 GPU에서 |
| `--time-scale 10` | 게임 시간 배속(기본 20). NavMesh 쓰는 괴물은 10부터 |

잘 되고 있는지 보는 법:

- `Connected to Unity environment`가 뜨면 연결 성공.
- 주기적으로 `Step: 20000. Mean Reward: 0.3` 같은 줄. Mean Reward가 올라가면 배우는 중. 평평하면 연습장·점수 설계 문제, 내려가면 꼼수를 찾았거나 learning_rate가 크다.
- 더 자세히는 `tensorboard --logdir results`. 곡선 넷만 본다. Cumulative Reward(핵심), Episode Length(공은 줄어야 정상), Entropy(천천히 내려가야 정상, 급락이면 조기 수렴), Value Loss(초반 커졌다 줄면 정상).
- 공 예제: 500스텝 상한이던 에피소드가 평균 69스텝으로 줄었다. 그게 "배웠다"의 증거였다.

## 4단계: 머리 파일 가져오기 (Unity)

- `results/<run-id>/<Behavior Name>.onnx`를 내려받아 `Assets/_Project/Data/Monster/Learning/`에 둔다.
- Behavior Parameters의 Model에 끌어 넣고 Behavior Type을 Inference Only. Play하면 코치 없이 혼자 움직인다.
- "잘한다"는 느낌이 아니라 숫자로 남긴다. 2026-10-22 공: 에피소드당 평균 69스텝, 1분간 도달 41회, 이탈·타임아웃 0. 다음 버전과 비교하려면 이런 숫자가 있어야 한다.
- 모델 파일 이름이나 커밋 메시지에 run-id를 남긴다.

## 결과가 나쁠 때 의심하는 순서

1. 연습장이 멀쩡한가. Heuristic으로 직접 조종해 본다.
2. 선수가 필요한 걸 볼 수 있나. 관측에 빠진 게 없나.
3. 점수에 꼼수가 있나. 결과 로그에서 행동 분포를 본다.
4. 그제야 설정 숫자. 하나씩 바꾸고 새 run-id로 돌려 TensorBoard에서 겹쳐 본다.

대부분 1~3에서 끝난다.

## 오늘 겪은 함정

- `setuptools` 81부터 `pkg_resources`가 사라져 ML-Agents가 시작조차 못 한다. 가상환경에 `pip install "setuptools<81"`.
- Unity 창이 뒤에 가려져 있으면 빌드도 Play도 거의 진행되지 않는다. 앞에 둔다.
- 에이전트 씬을 Play하면 `Assets/ML-Agents/Timers/`가 생긴다. `.gitignore`로 제외했다.
- Unity MCP `eval`은 `using` 줄을 못 받는다. 전체 이름(`Unity.MLAgents.Agent`)으로 쓴다.
