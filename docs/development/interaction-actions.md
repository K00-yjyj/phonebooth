# 새 상호작용과 키 설정 연결

작업: S15P31E107-259, S15P31E107-275. 기존 E 상호작용은 `IInteractable`, 새 키를 사용하는 행동은 아래 공통 규격을 사용한다.

이 규격은 루트 `AGENTS.md`의 개발 규칙이며 `CLAUDE.md`도 같은 지침을 가져온다. 새 상호작용 작업은 실제 행동과 공통 등록을 함께 구현한다. 등록된 행동의 키 설정·입력·대상 판정·안내는 공통 코드가 처리하므로 기능마다 HUD 코드를 추가하지 않는다. 임의의 고정 키 입력 코드에서 행동의 의미나 문구를 자동 추론하는 방식은 아니다.

## 기존 E 행동

`IInteractable`은 `Instruction`을 반드시 구현한다. 동작 이름과 `Press`(한 번)/`Hold`(길게)를 한 곳에서 정의하면 HUD가 누르는 방식·동작 이름·실제 설정 키를 조합해 한국어·영어 안내를 생성한다. 기능마다 완성된 안내 문장이나 HUD 분기를 추가하지 않는다. 정보를 빠뜨린 새 구현은 컴파일 오류로 잡히며, 비어 있는 정의는 입력과 안내 대상에서 제외한다.

```csharp
public InteractionInstruction Instruction =>
    new("interactionRepair", InteractionInputMode.Hold);
```

`Frontend`에는 `interactionRepair`의 동작 이름만 `수리하기` / `REPAIR`로 등록한다. 공통 템플릿은 한국어 `[{key}] 길게 눌러 {action}`, 영어 `HOLD [{key}] TO {action}`이다. 위 정의는 `[E] 길게 눌러 수리하기`로 표시되며, 키를 바꾸면 변경된 키를 표시한다. 길게 누르는 기능은 같은 `Instruction.IsHeld`로 지속 입력을 확인하고 기존 공통 대상 판정과 서버 검증을 유지한다.

한 번 누르는 행동은 `new("interactionDoorOpen")`처럼 동작 이름만 지정한다. `interactionDoorOpen`의 한국어가 `문 열기`이면 `[E] 문 열기`가 생성된다. 상태가 바뀌면 `Instruction`에서 다른 동작 이름을 반환할 수 있다. 층 번호가 필요한 동작은 `floor` 인수와 번역의 `{floor}`를 사용한다.

밸브 조작부 `ValveControl`도 이 정의를 사용한다. 압력 올리기·내리기는 Hold, 압력 확정은 Press다. `ValveMission`의 지속 입력은 선택된 조작부의 `Instruction.IsHeld`를 읽는다. `ValveStation`의 기존 안내 컴포넌트는 위치·시야 설정을 유지하고 문구 덮어쓰기를 비워 자동 문장을 사용한다. 보안 코드 키패드 버튼 `KeypadButton`은 `interactionKeypadDigit`·`interactionKeypadClear`·`interactionKeypadEnter`(모두 Press)를 쓰고, 숫자 버튼은 숫자를 `floor` 인수로 넘겨 `[E] 5 누르기`처럼 표시하며, 버튼이 작고 붙어 있어 `InteractionHint`의 `Requires Aim`을 켠다.

`CanInteract(player)`는 실제 사용 가능 조건이다. 위치·시선 조건은 같은 GameObject의 `InteractionHint`에서 `Anchor`, `Requires Aim`으로 지정한다. `Entry Key`가 비었거나 기존 기본값 `hudInteract`이면 자동 안내를 유지한다. 별도의 특수 문장으로 덮어쓸 때만 한영 Smart String 키를 지정하며, 동적 변경은 `SetEntry(string)`로 한다. 임의의 입력 코드에서 동작 의미를 추론하는 기능은 아니다.

사용 불가 사유를 표시하려면 `Instruction.UnavailableEntry`에 `Frontend` 한영 키를 제공한다. 같은 거리·시야·벽 판정으로 대상을 고르고, HUD는 해당 문장을 키 없는 정보 안내로 표시한다. `FindInteractable()`은 `CanInteract`가 참인 대상만 반환하므로 정보 안내 중에는 E 입력이 실행되지 않는다. 일반 수리는 본인의 누적 기여량이 50%에 도달했을 때 `hudRepairNeedsTeammate`를 표시하고, 아직 기여할 수 있는 팀원에게는 기존 Hold 안내를 표시한다. 수리가 완료되면 정보 안내도 사라진다.

`Instruction.HintOffset`은 안내 기준점에 더하는 월드 좌표 오프셋이다. 일반 수리는 충돌체 중앙과 실제 게이지의 높이 차를 적용해 키 안내와 완료 안내가 게이지 위에 뜨게 한다. 입력 대상의 거리·시야 판정은 기존 기준을 유지한다. `HasInteractionTarget()`도 실행 가능한 `FindInteractable()`을 기준으로 하므로 정보 안내만 있는 장치가 소지품의 E 사용을 막지 않는다.

## 새 키 행동

1. Project 창의 **Create → Factory Escape → Key Action**으로 에셋을 만든다. `Assets/_Project/Settings/Resources/ControlActions/` 안에 저장한다.
2. 에셋의 `Id`에 고유 이름(예: `door.open`), `Default Key`에 기본 키(예: G), `Settings Entry`에 설정 항목의 번역 키, `Action Entry`에 동작 이름의 번역 키(예: `interactionDoorOpen`), `Input Mode`에 `Press`/`Hold`를 지정한다. `Frontend` 한국어·영어에는 `문 열기` / `OPEN DOOR`처럼 동작 이름만 추가한다. HUD가 `[G] 문 열기`를 생성하고, Hold이면 길게 누르기 설명을 함께 생성한다. 필수 동작 이름이 없는 행동은 오류를 표시하고 등록·입력·안내에서 제외한다. 기본 키는 다른 행동과 겹치지 않게 고르고, 저장값을 찾는 ID는 배포 후 유지한다.
3. 대상 물체에 `KeyInteraction`을 붙여 `Action`에 위 에셋, `Target`에 충돌체, `Anchor`에 안내 위치를 연결한다. 충돌체를 비워 두면 같은 오브젝트의 충돌체를 쓴다. `Requires Aim`은 바라볼 때만 조작할지 정한다.
4. `On Pressed`에 시작/실행 함수를 연결한다. Hold 행동은 `On Held`에 매 프레임 지속 동작을, `On Released`에 종료 동작을 연결한다. 키를 떼거나 거리·시야·사용 조건을 벗어나거나 컴포넌트가 꺼지면 종료 이벤트를 한 번 호출한다. 기능 담당자는 잠김·잔량·진행 상태 등이 바뀔 때 `SetAvailable(bool)`로 사용 가능 여부를 제공한다. 기존 `IInteractable`은 E 경로로 계속 쓰므로, 새 키 행동은 `KeyInteraction`을 입력 진입점으로 쓴다.

이 등록으로 **설정 항목 생성·키 변경·저장·실제 입력·물체 옆 안내**가 연결된다. HUD나 `GameControlAction` enum에 새 분기를 추가할 필요가 없다. 설정 목록은 등록 수만큼 늘어나며 영역을 넘으면 스크롤한다. 새 에셋을 추가한 뒤에는 Play를 다시 시작한다.

일반 물체는 `InteractionTargeting`의 거리·시야·벽 가림 판정을 입력과 안내에 공통 적용한다. `InteractionDistance`는 플레이어 설정 거리 + 0.25 m이며 기본 유효 거리는 2.75 m다. 카메라에서 충돌체의 가장 가까운 표면까지 잰다. 화면 중앙으로 정확히 맞힌 대상을 우선하고, 없으면 허용 시야 안에서 중앙에 가까운 대상을 하나 고른다. `Requires Aim`을 켜면 중앙에서 18° 이내의 작은 빗나감까지 허용하며, 끄면 화면 안에 보이는 물체를 후보로 삼는다. 화면 밖·뒤쪽·벽 뒤·거리 밖에서는 입력과 안내가 함께 막힌다. 한 프레임에 같은 행동을 여러 번 실행하지 않는다. 메뉴·사망·입력 차단 중에는 사용하지 않는다.

기존 E 경로는 `FirstPersonPlayerController.FindInteractionCollider()`의 결과를 HUD와 실행이 함께 사용한다. 일반 아이템의 시야 여유는 중앙에서 32°, 엘베 내부 층 버튼은 18°다. 바깥 `CallButton`과 전화기 본체는 화면 안에 보이면 후보가 된다. 현재 층 내부 버튼은 후보에서 제외하고, 해당 버튼을 정확히 바라볼 때 옆의 다른 층을 대신 선택하지 않는다. 새 `IInteractable`은 기본 32°를 적용하고 `InteractionHint.RequiresAim`으로 시야 조건을 지정할 수 있다.

내 플레이어에 붙은 장비는 `Local Equipment`를 켜서 접근 거리 판정을 생략한다. 다른 사람 장비는 선택하지 않는다. 첫 사용 안내를 끝낸 경우 `SetHintVisible(false)`로 안내만 숨기고 행동은 계속 쓸 수 있다. 서버 권한이 필요한 행동은 연결된 기능의 기존 서버 검증을 거친다.

## 키패드·밸브·배전반 조준 표시 (S15P31E107-504)

보안 코드의 숫자·C·OK 버튼과 밸브의 바퀴·배출 레버·확정 버튼을 선택하면 배전반과 같은 작은 빈 원과 선택 테두리를 표시한다. `InteractionPrompt`는 실제 E 입력과 같은 `FindInteractionCollider()` 결과를 HUD의 `SetAimTarget`에 전달한다. S15P31E107-505에서 develop에 병합한 공통 조준 표시를 사용하며 별도 조준 판정이나 입력을 추가하지 않는다.

키패드·밸브의 선택 대상이 `CanInteract(player)`를 통과하면 원을 연두색 `#B7DE62`로 표시한다. 정답 코드·목표 압력과는 관계없는 사용 가능 표시다. 잠김·완료·다른 참가자의 밸브 사용·거리 이탈·벽 가림 때는 해당 조작부가 공통 대상 선택에서 제외된다. 다른 사용 가능한 대상을 선택했다면 그 대상의 기존 공통 표시는 유지한다. 메뉴·사망·입력 차단·커서 해제 때는 조준 표시를 숨긴다. 이번 작업은 엘리베이터와 다른 기믹의 공통 표시를 변경하지 않는다.

공통 `InteractionAimGraphic` 렌더러를 재사용하며 배전반의 케이블 보유 중 빈 단자 표시·E 놓기는 유지한다. 큰 충돌체가 화면 가로·세로 40%를 넘으면 테두리를 생략하는 공통 규칙도 유지한다. 프리팹·조작 충돌체·네트워크 상태·키 설정·한영 문구는 변경하지 않는다.

검증은 별도 Bootstrap Play 세션에서 `tools/gimmick-checks/MissionAimChecks.cs`의 `Start` → `Run`을 Pipeline `run_script`로 호출한다. 운영 설정을 복제해 키패드·밸브·배전반을 배치하고 검증 중에만 괴물·엘리베이터·플레이어 자동 입력을 멈춘다. 종료 시 Play를 멈추며 복제 설정·테스트 조명·촬영 위치를 운영 에셋에 저장하지 않는다.

2026-11-05, 공통 조준점 S15P31E107-505가 포함된 `develop` 0e57ab75 통합본에서 Unity 6000.3.26f1 컴파일·공통 UI C# 3개 lint 오류 0개, 실제 Gameplay 로컬 Host의 키패드·밸브 193개 조건과 배전반 107개 회귀 조건을 통과했다. 15개 조작부의 실제 E 대상·연두색 빈 원·선택 테두리, 숫자·C·OK 실행, 밸브 증감·확정, 잠김·완료·거리·벽·사망·입력 차단·커서 해제, E→F 재설정과 한영 안내를 포함한다. 사용할 수 없는 조작부가 제외된 뒤 다른 사용 가능한 대상이 선택되면 그 대상의 공통 강조가 일치하는지도 확인한다.

다른 참가자의 밸브 사용은 복제된 작업자 상태를 모사한 검사이며 별도 Client는 실행하지 않았다. 실제 키보드 홀드·인터넷 지연·플레이어 빌드는 미검증이다. 로컬 증거는 작업 폴더 밖 `outputs/keypad-valve-aim-504-evidence/`의 `common-aim-checks.json`, `common-switchboard-checks.json`, `keypad.png`, `valve.png`에 보관한다.

## 이미 있는 입력 코드

입력을 자체 처리하는 장비는 동일한 에셋을 `GameSettings.GetKey(action)` 또는 `GameSettings.GetKey("행동 ID")`로 읽는다. 안내는 같은 에셋을 사용한다. `Input.GetKeyDown(KeyCode.G)`처럼 직접 지정한 키는 설정 변경을 읽지 않으므로 이 공통 조회를 사용한다.

현재 연결한 행동:

| 행동 ID | 기본 키 | 입력 소비자 |
| --- | --- | --- |
| `item.use` | E | 플레이어 `KeyInteraction` → `RecoveryItemUse.UseSelected` |
| `item.drop` | G | 플레이어 자식 `ItemDrop`의 `KeyInteraction` → `ItemDrop.DropSelected` |
| `flashlight.toggle` | F | `Flashlights.ReadInput` |
| `flashlight.reload` | R | `Flashlights.ReadInput` |
| `pda.toggle` | Tab | `PdaController.Update` |
| `spectator.previous` | A | `FirstPersonPlayerController.UpdateSpectatorCamera` |
| `spectator.next` | D | `FirstPersonPlayerController.UpdateSpectatorCamera` |
| `spectator.monster` | F | `FirstPersonPlayerController.UpdateSpectatorCamera` |

`item.use`는 기본 상호작용과 키를 공유할 수 있다. 같은 키일 때 플레이어 컨트롤러가 월드 상호작용을 먼저 실행하고, 대상이 없으면 `KeyInteraction.TryExecuteInteractionKey`로 전달한다. `KeyInteraction.Update`에서는 같은 입력을 중복 실행하지 않으며 월드 대상이 있을 때 콜라 사용 안내도 숨긴다. 다른 이동·장비 키의 중복 검사는 유지한다. (S15P31E107-317)

관전 세 행동은 `GameKeyAction.SpectatorOnly`가 켜진 사망자 전용 키다. 생존 중 조작과는 키가 겹쳐도 되며 관전 행동끼리의 중복은 계속 금지한다. 기존 저장 인덱스와 생존 키 중복 검사는 유지한다. 관전은 기존 카메라 입력 소비자에서 처리하며 월드 물체의 거리·시선·생존 판정을 쓰는 `KeyInteraction`에 중복 등록하지 않는다. 실제 입력은 `GameSettings.GetKey(행동 ID)`, 하단 안내는 같은 에셋의 `KeyBindingHint`를 읽는다. 괴물시점은 `Input.GetKey`로 누르는 동안만 유지하며 화면 문구에는 홀드를 붙이지 않는다. 환풍구·눈 위치의 벽 겹침에서는 기본 생존자 관전으로 복귀하며, 메뉴·포커스 상실 뒤에는 키를 놓고 다시 눌러야 재진입한다. (S15P31E107-277)

예를 들어 F→G, R→H로 바꾸면 실제 장비 입력도 G/H를 읽고 안내도 `[G] 손전등 ON/OFF`, `[H] 배터리 교체`가 된다. 손전등 시작 엘베 안내·배터리 교체 안내의 표시 조건은 그대로 적용한다.

시작 엘베에서는 손전등 안내 바로 아래에 PDA 열기/닫기(기본 Tab)를 표시한다. 두 줄은 같은 문 열림·탑승 영역 조건을 사용하고 엘베 밖에서는 함께 숨긴다. `hudStartEquipment`와 배터리 교체를 포함하는 `hudStartEquipmentControls`는 `toggleKey`·`pdaKey`·`reloadKey`로 실제 설정 키를 읽는다. PDA 안내는 `pda.toggle`을 사용하며 전화부스 안내에는 붙이지 않는다.

공통 안내는 38 크기와 얇은 외곽선을 사용한다. 검은 배경은 실제 글자 영역에 좌우 각 12·상하 각 6의 여백을 더해 자동으로 맞춘다. 새 문구·변경 키·언어·줄 수마다 HUD가 같은 방식으로 처리하므로 물체별 배경 크기를 따로 지정하지 않는다.

기존 이동·상호작용·앉기와 숨긴 Slot1~4의 저장 인덱스는 유지한다. 새 행동의 키는 `GameSettingsData.ActionKeys`에 ID로 저장한다. 예전 저장에는 새 항목의 기본 키가 적용된다. 새 행동끼리와 기존 조작 키 사이의 중복 선택을 막으며, 적용·취소·조작 탭 초기화는 기존 설정 흐름을 따른다.

## 확인 결과

S15P31E107-275: 동작 정보로 문장을 생성하는 한영 UI·동일 템플릿의 대상/층 변경·키 재지정·배경 크기·기존 문구 보존, 별도 키의 Press/Hold·해제·거리·벽·사용 불가·비활성화 처리를 API 77개 조건으로 확인했다. 실제 Gameplay 로컬 호스트에서 수리 대상 선택·시작 RPC·진행 증가·키를 누르지 않을 때 정지·진행도 유지 7개 조건을 확인했다. 별도의 누락 구현을 컴파일하여 `IInteractable.Instruction` 미구현이 CS0535로 차단되는 것도 확인했다. 실제 키보드 홀드 조작감과 별도 클라이언트 멀티플레이는 미검증이다.

최신 develop `79697ac` 통합 후 별도 Unity 6000.3.26f1 배치 에디터에서 전체 소스 컴파일과 46개 조건 검증을 통과했다. 실제 `ValveStation` 프리팹의 3개 조작부 정의·자동 문구 사용, 한영 템플릿·E/G 키 변경·Press/Hold·기존 수리/층 안내·번역 보존·행동 에셋·모든 구체 `IInteractable` 구현을 확인했다. 추적 중인 C# 125개 lint 오류는 0개다.

공통 입력·대상 판정 45개 조건과 새 행동의 설정 생성·저장 호환·재지정·중복 검사·적용/취소/초기화 19개 조건을 확인했다. 실제 Gameplay 로컬 호스트에서 배터리 줍기·엘베 호출·층 이동·전화기 사용을 API로 확인했다. 최종 안내 스타일은 38 크기이며 한영 가독성·배경 자동 조절 34개 조건을 확인했다. 세부 범위는 [HUD 검증 문서](hud-preview.md#검증-범위)를 따른다.

검증 후 사용자의 저장 설정을 복원했고 임시 에셋·오브젝트·검증 소스·이미지는 커밋하지 않는다. 실제 키보드 입력과 별도 클라이언트의 멀티플레이 검증은 위 API 검사에 포함하지 않았다.

## 담당자 공유문

플레이어 담당: 사용자 승인에 따라 E 대상 선택을 `InteractionTargeting`으로 통일했습니다. HUD도 같은 결과를 사용하며 기본 유효 거리 2.75 m와 물체별 시야 여유를 적용합니다. 이동 코드와 서버 검증은 유지했습니다. 현재 층 내부 버튼을 바라볼 때 옆 층을 대신 실행하지 않습니다.

장비·전화 담당: F/R 입력을 공통 키 설정으로 연결해 실제 조작과 안내가 같이 바뀝니다. 수화기 화면을 연 프레임에는 같은 E를 내려놓기로 재처리하지 않습니다. 기존 장비·전화 RPC는 유지했습니다. 새 키 행동은 위 등록 규격을 사용해 주세요.
