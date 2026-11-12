# 괴물 AI 학습 (ML-Agents)

Unity `com.unity.ml-agents` 4.1.0과 학습 서버의 ML-Agents release_23(Python 3.10, 통신 API 1.5.0)을 쓴다.
학습 설정은 `configs/`에 두고, 빌드 결과물과 학습 결과(`Builds/`, `results/`)는 커밋하지 않는다.

## 흐름

1. Unity 메뉴 `Tools > Monster AI > Build PipelineTest Linux Server`로 `Builds/LinuxServer/PipelineTest/`에 Linux Dedicated Server 빌드를 만든다.
2. 그 폴더를 zip으로 묶어 학습 서버(JupyterHub)에 올리고 `~/monster-ai/builds/<run-id>/`에 푼다. `configs/*.yaml`도 `~/monster-ai/configs/`에 올린다.
3. 서버에서 학습한다. 팀은 GPU 1번만 쓰고(`~/.bashrc`의 `CUDA_VISIBLE_DEVICES=1`, 프로그램 안에서는 `cuda:0`), 공용 서버라 `--num-envs`는 8~16 이하로 둔다. 명령줄에 토큰·비밀번호를 쓰지 않는다.

```sh
source /opt/tljh/user/bin/activate ~/envs/mlagents
cd ~/monster-ai
mkdir -p builds/pipeline-v001 && unzip -o ~/PipelineTest-linux-server.zip -d builds/pipeline-v001
chmod +x builds/pipeline-v001/PipelineTest.x86_64
tmux new -s pipeline
nvidia-smi
mlagents-learn configs/pipeline_test.yaml --env=builds/pipeline-v001/PipelineTest.x86_64 \
  --run-id=pipeline-v001 --no-graphics --num-envs=8 --torch-device cuda:0
```

4. 결과 `results/pipeline-v001/PipelineTest.onnx`를 내려받아 `Assets/_Project/Data/Monster/Learning/`에 넣고, 씬의 `Behavior Parameters`에 Model로 연결한 뒤 Behavior Type을 `Inference Only`로 바꿔 Play로 확인한다.

## 빌드할 때 생기는 변경

- 빌드 메뉴는 끝나면 활성 플랫폼을 원래(Windows)로 되돌린다. 되돌리는 동안 에셋을 다시 가져오므로 몇 분 걸린다.
- Linux 빌드가 `Packages/manifest.json`에 `com.unity.sdk.linux-*`, `com.unity.toolchain.win-x86_64-linux`를 자동으로 넣는다. 빌드하는 PC에서만 필요하므로 커밋하지 않는다.
- 빌드가 `Assets/_Project/Settings/Rendering/*.asset`, `UI/Fonts/Frontend-Korean.asset`, `ProjectSettings/ScriptableBuildPipeline.json`을 다시 쓰기도 한다. 의도한 변경이 아니면 되돌린다.
- 에이전트 씬을 Play하면 `Assets/ML-Agents/Timers/`가 생긴다. `.gitignore`로 제외했다.

## 파이프라인 테스트

- 씬 `Assets/_Project/Scenes/Sandbox/MlAgentsPipelineTest.unity`, 에이전트 `Scripts/Monster/Learning/PipelineTestAgent.cs`, 설정 `configs/pipeline_test.yaml`.
- 구가 목표 큐브에 닿으면 +1, 바닥을 벗어나면 -1, 매 스텝 `-1/MaxStep`. 목표는 에피소드마다 무작위.
- Behavior Type이 `Heuristic Only`면 방향키로 직접 움직여 씬을 확인할 수 있다.

## 괴물 방 선택 학습 (v1)

- 씬 `Scenes/Sandbox/MonsterTraining.unity`, 괴물 `Prefabs/Monsters/Learning/MonsterTrainee.prefab`, 에이전트 `Scripts/Monster/Learning/MonsterAgent.cs`, 설정 `configs/monster_room_choice.yaml`, 빌드 메뉴 `Tools > Monster AI > Build MonsterTraining Linux Server`.
- 한 판은 600초라 결정이 판당 20~40번뿐이다. `--time-scale`은 10에서 시작한다.

```sh
source /opt/tljh/user/bin/activate ~/envs/mlagents
cd ~/monster-ai
mkdir -p builds/room-v001 && unzip -o ~/MonsterTraining-linux-server.zip -d builds/room-v001
chmod +x builds/room-v001/MonsterTraining.x86_64
tmux new -s room
mlagents-learn configs/monster_room_choice.yaml --env=builds/room-v001/MonsterTraining.x86_64   --run-id=room-v001 --no-graphics --num-envs=8 --time-scale=10 --torch-device cuda:0 --timeout-wait=600
```

- `--timeout-wait=600`: 결정은 순찰 중·등장 180초 뒤에만 나와서 판에 따라 수십 초 동안 Unity가 조용하다. 기본 60초면 학습기가 env를 재시작한다.
- 서버에 `unzip`이 없다. `python -m zipfile -e <zip> <폴더>`로 풀고 `chmod +x`로 실행 표시를 붙인다.
- `Ctrl+C` 뒤 다시 시작하기 전에 `pgrep -fc MonsterTraining`이 0인지 확인한다. 남은 Unity가 새 학습기에 붙으면 `'StrictVersion' object has no attribute 'version'`으로 멈춘다(`pkill -f MonsterTraining.x86_64`로 정리).

- 결과 `results/room-v001/MonsterRoomChoice.onnx`를 `Assets/_Project/Data/Monster/Learning/`에 넣고 `MonsterTrainee.prefab`의 Behavior Parameters Model에 연결, Behavior Type을 `Inference Only`로 바꿔 학습 씬을 Play한다.

## 괴물 방 선택 재학습 (room-v006, S15P31E107-570)

- 설정 `configs/room_v006_stage1.yaml`. 관측이 77로 바뀌어 이전 모델에서 이어 학습하지 않는다. 괴물은 `Prefabs/Monsters/Monster.prefab`을 쓴다(`MonsterTrainee.prefab`은 없어졌다).
- 학습 속도 규칙에 따라 `--num-envs=32`, `--time-scale=20`으로 돌린다(위의 8~16 제한보다 크므로 `htop`으로 공용 서버 부하를 확인하고, 다른 팀에 영향이 있으면 줄인다).

```sh
source /opt/tljh/user/bin/activate ~/envs/mlagents
cd ~/monster-ai
mkdir -p builds/room-v006 && python -m zipfile -e ~/MonsterTraining-linux-server.zip builds/room-v006
chmod +x builds/room-v006/MonsterTraining.x86_64
pgrep -fc MonsterTraining
tmux new -s room6
mlagents-learn configs/room_v006_stage1.yaml --env=builds/room-v006/MonsterTraining.x86_64 \
  --run-id=room-v006 --no-graphics --num-envs=32 --time-scale=20 --torch-device cuda:0 --timeout-wait=600
```

- 볼 것: Mean Reward가 시작 값에서 오르는지, Policy Entropy가 2.079(8칸 무작위)에서 내려가는지, 판 종료 로그(`results/room-v006/run_logs/Player-N.log`)의 `고른 방 적중` 횟수가 늘어나는지.
- 결과 모델은 같은 시드로 규칙 선택과 비교해 나을 때만 7개 괴물 프리팹(`Monster.prefab`, `Variants/` 6종)에 연결하고 `MonsterSettings._useLearnedRoomChoice`를 켠다.
