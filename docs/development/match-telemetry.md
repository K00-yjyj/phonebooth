# 매치 로그 수집 (S15P31E107-370)

배포한 게임에서 실제 사람이 한 판의 플레이어·괴물 움직임과 사건을 모아 괴물 AI 학습·분석에 쓴다. 설계 배경은 [괴물 방 선택 학습](monster-learning.md)의 "매치 로그" 섹션이다.

## 흐름

1. 괴물을 스폰한 서버(호스트)가 `MatchRecorder.Begin`으로 기록을 시작한다(`MonsterSpawner`). 클라이언트는 아무것도 기록·전송하지 않는다. 학습 씬은 `MonsterSpawner`를 쓰지 않으므로 기록하지 않는다.
2. 줄은 메모리(`StringBuilder`)에 모으고 `_flushSeconds`(5초)마다 스레드 풀에서 `persistentDataPath/matchlogs/<UTC 시각>-<seed>.jsonl`에 덧붙인다.
3. 결과 화면이 정해지면(`ElevatorSync.ResultsShown`) `end` 줄을 쓰고 백그라운드에서 `.jsonl.gz`로 압축한 뒤 업로드 대기열에 넣는다. 판 도중 씬이 사라지면(방 나가기·종료) `aborted`로 끝낸다.
4. `MatchLogUploader`가 한 번에 하나씩 `POST https://k15e107.p.ssafy.io/api/telemetry/matches`(본문 gzip, `application/octet-stream`)로 보낸다. 성공·4xx면 파일을 지우고, 연결 실패·5xx면 남겨 다음 실행 때 다시 보낸다. 기록 중 꺼진 `.jsonl`도 다음 실행 때 압축해 보낸다. 남은 파일은 최대 20개, 넘으면 오래된 것부터 지운다.
5. 백엔드(`backend/.../telemetry`)는 gzip 첫 줄이 `{"type":"match"`인지, 1 MB 이하인지, 디스크 여유가 1 GB 넘는지 확인하고 `telemetry/<UTC 날짜>/<ms>-<uuid>.jsonl.gz`로 저장한다. DB는 쓰지 않는다.

## 호스트 부담을 줄인 방식

- 숫자는 `StringBuilder`에 자릿수를 직접 써서 샘플마다 문자열을 만들지 않는다. 문자열 할당은 flush(5초에 한 번)와 처음 보는 방·플레이어 이름 정도다.
- 파일 쓰기·압축·파일 읽기는 스레드 풀, 전송은 `UnityWebRequest` 비동기라 메인 스레드가 디스크·네트워크를 기다리지 않는다.
- 예상 크기: 10분 4인 판에 위치 약 6천 줄 + 소음 약 5천 줄, 원본 1 MB 미만, 압축 후 약 100~200 KB.

## 설정

`Settings/Resources/MatchTelemetry.asset`(`MatchTelemetrySettings`)에서만 조정한다.

| 값 | 기본 | 뜻 |
| --- | --- | --- |
| `_idleSampleSeconds` / `_chaseSampleSeconds` | 0.5 / 0.2 | 위치 샘플 간격. 괴물이 추격 중이면 짧은 쪽 |
| `_uploadFromEditor` | 꺼짐 | 에디터 테스트 판이 학습 데이터에 섞이지 않게 한다. 파일은 에디터에서도 남는다 |
| `_maxUploadBytes` | 1 MB | 서버 `app.telemetry.max-bytes`와 웹 Nginx 기본 요청 한도에 맞춘다 |

`_enabled`를 끄면 기록·업로드를 모두 하지 않는다.

## 형식 (schema 4)

한 줄에 JSON 하나. 좌표는 **cm 정수**, `t`는 판 시작(괴물 스폰) 뒤 **ms 정수**, `yaw`는 도 단위다. 플레이어는 로비 자리 번호 `p0`~`p3`, 괴물은 `m`이다.

```
{"type":"match","schema":4,"seed":123,"version":"1.0","build":"...","utc":"...","players":4,"difficulty":0,"monsterMode":"Heuristic","runId":"853e...","round":0}
{"t":0,"type":"room","id":0,"name":"1F_Corridor_A","floor":0,"levels":1,"x0":3600,"z0":3000,"x1":4200,"z1":4800}  생성된 방(cm 범위)
{"t":0,"type":"booth","id":"b0","x":...,"y":...,"z":...}           전화부스
{"t":0,"type":"placed","id":"q0","kind":"ValveMission","x":...,"y":...,"z":...,"floor":1}  미션 배치
{"t":500,"type":"pos","who":"p0","x":1234,"y":0,"z":-560,"yaw":90,"alive":1,"light":0,"crouch":0,"booth":0,"talk":1,"voice":-32,"hits":0,"bat":1,"charge":87}
{"t":500,"type":"pos","who":"m","x":...,"y":...,"z":...,"yaw":...,"state":"Patrol","vent":0,"aware":40,"target":"p1"}
{"t":812,"type":"noise","kind":"Run","x":...,"y":...,"z":...,"floor":1}
{"t":900,"type":"heard","x":...,"y":...,"z":...}  checked도 같음. 순찰 지점 위치(이름이 모두 같아서 위치로 구분)
{"t":950,"type":"state","state":"Chase"}           괴물 상태가 바뀐 순간
{"t":950,"type":"chase","target":"p0"}             hit·kill도 같은 모양
{"t":990,"type":"vent","in":1}
{"t":0,"type":"mission","completed":0,"target":4}   미션 배치 직후 한 번, 완료될 때마다
{"t":9000,"type":"mission","completed":1,"target":4,"mission":"q0","by":["p0","p2"]}  완료 줄에만 mission·by
{"t":8000,"type":"touch","mission":"q0","who":"p2"}   그 사람이 그 미션을 처음 조작
{"t":8500,"type":"fail","mission":"q0"}               오입력(경보·잠김)
{"t":0,"type":"info","mission":"q1","period":36000}   정보 교환형 정보가 바뀔 때 새 주기(ms)
{"t":3000,"type":"pickup","who":"p0","item":"Battery"}
{"t":4000,"type":"phone","booth":"b0","state":"Dialing","who":"p0","peer":"b3"}  부스 상태·수화기 든 사람이 바뀔 때
{"t":5000,"type":"mimic","who":"p1"}                  괴물이 흉내 낸 목소리의 주인
{"t":6000,"type":"leave","who":"p3"}                  접속 종료
{"t":0,"type":"waypoint","id":"w5","x":...,"y":...,"z":...}  순찰 지점(처음 나올 때 한 번)
{"t":2005,"type":"patrol","mode":"rule","room":"w1","ambush":0,"mimic":0,"vent":"Rule","options":["w0","w1"]}  순찰 방 결정
{"t":14168,"type":"seen","who":"p0","dist":396}       괴물 시야에 들어온 순간(cm). unseen은 벗어난 순간
{"t":14237,"type":"heal","who":"p0"}                  회복 아이템으로 피격 수가 줄었다
{"t":20000,"type":"revive","who":"p2"}                재세동기로 부활(S15P31E107-449). 부활은 heal로 남기지 않는다
{"t":15000,"type":"drag","who":"p1","by":"p0"}        시체 끌기 시작. drop은 놓음
{"t":4123,"type":"elevator","kind":"floor","who":"p0","floor":2}  허락된 요청. depart·cancel은 floor 없음
{"t":5003,"type":"perf","fps":59,"rtt":{"p1":45}}     flush(5초)마다 호스트 평균 FPS, 플레이어별 왕복 지연(ms)
{"t":1300,"type":"death","who":"p0"}
{"t":463000,"type":"end","reason":"escaped","escaped":["p1"]}
```

- `end.reason`: `escaped`(1명 이상 탈출), `allDead`, `departedEmpty`(빈 엘리베이터 출발), `aborted`(결과 전에 끝남).
- `noise`는 누가 냈는지 없다. 같은 시각 가장 가까운 플레이어 위치로 추정한다.
- 맵 모양은 schema 3부터 `room` 줄로 남는다. 바닥 타일 범위라 `PdaMapSource`의 방 영역과 같다. 그 전 로그는 `seed`로 같은 맵을 다시 만들어야 하고, 맵 생성 코드가 바뀐 판은 재현되지 않는다.
- `booth`·`placed`는 괴물보다 늦게 스폰되면 `t`가 0보다 크다. 미션 ID `q0`~는 이 순서다.
- `pos` 플레이어 추가 값(schema 3, S15P31E107-434): `crouch` 웅크림, `booth` 전화부스 안, `talk` 말하는 중(`ProximityVoice.IsSpeaking`), `hits` 받은 피격 수, `bat` 가진 배터리 수, `charge` 손전등 잔량(%). 괴물 `aware`는 인지 게이지(%).
- schema 4(S15P31E107-435): `runId`는 성공해서 이어지는 단계끼리 같고(사이트 전적의 게임 ID와 같은 `RoundContinuation.RunId`), `round`는 그 게임에서 이미 성공한 단계 수다.
- schema 5(S15P31E107-451): `pos.voice`는 직전 위치 샘플 뒤 호스트가 받은 그 사람 음성 프레임 중 가장 큰 RMS 음량(dBFS 정수, 0이 최대)이다. 음성이 없으면 -100. 음성은 VAD를 통과한 프레임만 오므로 조용한 방 잡음도 값으로 찍힐 수 있다. `talk`는 VAD 유지 시간(1초)과 주변 소리 때문에 실제보다 길게 잡히므로(1.0.8 실제 판 60~85%) 말한 양·크기는 `voice`로 본다.
- schema 6(S15P31E107-491, 플레이어 봇 학습용): 플레이어 `pos`에 `vx`·`vy`·`vz`(직전 샘플 대비 속도 cm/s, 첫 샘플엔 없음), `pitch`(동기화된 시선 상하 각도, 도), `run`(달리기 애니메이션), `sees`(그 사람 카메라 피벗 기준 반각 50° 안에 괴물 가슴이 들어오고 벽에 가리지 않음), `aim`(시선 3 m 안에 맞은 미션 `q#`·부스 `b#`, 없으면 키 없음). 미션 조작은 `work` 사건 `{"type":"work","mission":"q3","who":"p0","step":"start","value":25}`로 서버 검증을 통과한 단계마다: 수리 `start`·`progress`(25·50·75)·`stop`·`away`(거리 이탈)·`capped`(기여 상한), 밸브 `turnUp`/`turnDown`·`target`·`release`·`confirm`(값은 압력), 키패드 `key`(누른 뒤 자릿수)·`clear`·`enter`(1 맞음/0 틀림), 발전기 `insert`·`required`·`start`·`stop`, 배전반 `pick`(전선)·`wire`(전선×10+소켓), 전화 배터리 `battery`(삽입 수), 유리 미로 `button`. 완료는 그대로 `mission` 사건. 입력 키·PDA 열림·클라이언트의 로컬 조준은 호스트가 몰라 남기지 않는다.
- 입력 샘플(S15P31E107-492, schema 6 선택 필드): 플레이어 `pos`에 `ix`·`iz`(이동 키 −1/0/1, x는 좌우·z는 앞뒤), `keys`(비트: 1 달리기, 2 웅크리기, 4 상호작용 키 누름, 8 PDA 열림), `look`(상호작용 판정과 같은 조준 대상의 미션 `q#`·부스 `b#`). 플레이어 본인이 `PlayerInputReporter`(NetworkPlayer 프리팹)로 샘플 주기마다 서버에 보내고, 서버는 2초 안에 받은 마지막 값을 붙인다. 죽었거나 매치 로그가 꺼져 있으면 보내지 않아 키가 없다.
- 숨기(S15P31E107-578, schema 6 선택 필드): 플레이어 `pos`에 `hid`가 붙는다. 문이 닫힌 캐비닛 안이면 `"c"`, 드럼통 안이면 `"d"`다. 숨지 않았으면 키가 없다. 전화부스는 유리라 숨는 곳으로 치지 않으며 기존 `booth` 값으로 남는다. 괴물의 숨은 곳 판정(`HidingSpots.Holding`)과 같은 기준이다.
- 괴물의 플레이어별 기억(S15P31E107-579, schema 6에 추가된 사건): 판이 끝날 때 `end` 줄 바로 앞에 플레이어마다 `{"type":"memory","who":"p0","chases":2,"hits":1,"hidC":1,"hidD":0,"hidB":0,"vanished":1,"escOther":0,"escMate":0,"escSame":2,"seen":5300,"run":2100,"alone":5300}`이 남는다. `chases` 쫓기 시작한 횟수, `hits` 맞힌 횟수, `hidC`·`hidD`·`hidB` 문 앞 포위가 시작된 캐비닛·드럼통·전화부스 횟수, `vanished` 숨는 곳 근처에서 놓치고 끝내 못 찾은 횟수, `escOther`·`escMate`·`escSame` 놓쳤을 때 다른 층·동료 쪽·같은 층으로 달아난 횟수, `seen`·`run`·`alone` 괴물 눈에 보인 시간과 그중 달리던 시간·주변에 동료가 없던 시간(ms). 괴물이 한 번도 보거나 쫓지 않은 플레이어는 줄이 없다. 값의 뜻은 `MonsterPlayerMemory`와 같다.
- `patrol.mode`: `exit` 탈출구 쪽 방, `learned` 학습 모델, `rule` 관심도 가중치, `presence` 사람 판 로그로 학습한 예측 확률 가중치(S15P31E107-609). `options`는 그때 고를 수 있던 순찰 지점, `ambush`는 도착 뒤 매복(ms, 학습 모델만), `mimic`·`vent`는 학습 모델 결정. 학습 모델의 선택 확률은 ML-Agents가 밖으로 주지 않아 남기지 않는다.
- `seen`·`unseen`은 같은 대상이 0.3초 이상 이어질 때만 남는다(S15P31E107-438). 시야 끝·벽 모서리의 프레임 단위 깜빡임을 거르기 위해서이고, `t`는 실제 순간보다 0.3초 늦다.
- 게임에 부활은 없다. 회복은 `heal`, 쓰러진 팀원 옮기기는 `drag`·`drop`으로 남는다.
- 배터리 사용은 `bat`가 줄고 `charge`가 100으로 뛰는 것으로 본다. 웅크림·손전등·말하기는 위치 샘플 간격(0.5초, 추격 중 0.2초)으로만 남는다.
- `mission.by`(schema 2, S15P31E107-433): 그 미션 장치를 조작한 플레이어 전원. 서버 검증을 통과한 조작(수리 게이지 채우기, 밸브 돌리기·확정, 키패드 누르기, 전선 꽂기, 부품 끼우기·시동, 유리 미로 버튼, 회선 출력 조절)이면 실패한 시도도 포함한다. 정보를 불러 준 사람은 들어가지 않는다. 장치 없이 완료 처리된 미션(단말기·부스 없음)은 `by`가 없다. 서버는 같은 값을 `MissionDirector.CompletionsBy(clientId)`로 판 동안 보관한다.
- 형식을 바꾸면 `MatchRecorder.SchemaVersion`을 올리고 이 표를 고친다.

## 개인정보

닉네임·클라이언트 ID·IP·음성은 남기지 않는다. 음성 내용은 남지 않고, 말한 사실과 크기만 `noise`의 `Voice`, `pos.talk`·`pos.voice`로 남는다. **공개 배포 전에 첫 실행 안내와 끄기 설정을 붙여야 한다**(후속 Task).

## 접속 실패·예외 보고 (S15P31E107-548)

매치 로그와 별개로, 게임이 켜져 있는 동안 `ErrorReporter`가 **접속 결과·연결 끊김·런타임 예외**를 한 건씩 `POST https://k15e107.p.ssafy.io/api/telemetry/errors`(JSON, 주소는 `MatchTelemetry.asset`의 `_errorUrl`)로 보낸다. 플레이어 PC의 `Player.log`를 받지 않아도 어느 버전·씬에서 무슨 오류가 나는지 보려는 용도다. `_enabled`·`_uploadFromEditor`를 매치 로그와 같이 따른다.

- `kind`: `exception`·`error`·`assert`(`Application.logMessageReceivedThreaded`), `connect`(`NetworkSession` 방 만들기·참가 실패, 로그인·지역 선택 실패 포함, 메시지 앞에 `host:`/`join:`), `connected`(성공, 메시지 `host`/`join`, 실패율의 분모), `relay`(`RelayProtocolFallback`·`RelayRegionSelector`가 정상 경로를 벗어난 판정: UDP 막힘·WSS 사용, DTLS 확인 불가, QoS 측정 실패·결과 없음), `disconnect`(`OnClientDisconnectCallback`의 `DisconnectReason`, 방장이 나간 정상 종료도 섞인다), `transport`(`NetworkManager.OnTransportFailure`, UDP 61초 실패·WSS 3초 멈춤처럼 끊김 콜백 없이 Netcode가 끝날 때), `hitch`(접속 중 한 프레임이 1초 이상 멈춤, 메시지는 멈춘 초, 실행당 10건), `crash`(지난 실행이 정상 종료되지 않음. `ErrorReporterRuntime`이 5초마다 `persistentDataPath/error-report-launch.json`에 씬·역할·경과 초·직전 로그를 쓰고 `OnApplicationQuit`에 지우므로, 다음 실행에 파일이 남아 있으면 그 실행의 `launchId`로 보고한다. 5초 저장 사이의 마지막 몇 초가 빠지므로 `breadcrumbs`에는 Unity가 끝까지 쓴 지난 실행 로그(`Player-prev.log`) 끝 8000자를, `stack`에는 엔진 크래시 때 `%TEMP%\회사\제품\Crashes\Crash_*\error.log`의 끝 8000자를 넣는다. 두 파일은 마지막 저장 시각 1분 전~10분 뒤에 쓰인 것만 쓴다. 메시지 끝의 `엔진 크래시 기록 있음`/`없음(강제 종료·멈춤·전원 꺼짐)`으로 둘을 가른다. S15P31E107-560), `update`(Velopack 업데이트 확인·다운로드 실패), `account`(실행 코드 로그인 실패, 토큰 확인이 401 외로 실패).
- 함께 보내는 값: `message`(2000자), `stack`(8000자), `version`, `os`, `scene`, `role`(`host`·`client`·`server`·`offline`), `runId`(매치 로그와 같은 게임 ID), `launchId`(실행마다 새 GUID, 같은 실행의 보고만 묶인다), `uptime`(켠 뒤 초). 접속·끊김에는 `protocol`(`DTLS`/`WSS`, 성공 때)·`region`(방장 성공 때 Relay 지역)·`seconds`(접속은 시도부터 결과까지, 끊김은 접속 뒤 지난 초)·`rtt`(끊기기 직전 `NetworkLatency.LastKnownRtt` ms, 없으면 생략)가 붙는다. 로그 보고와 `crash`에는 `breadcrumbs`(직전 Debug 로그 20줄의 종류와 첫 줄, 줄당 200자)가 붙는다.
- 로그·`connect`·`relay`·`update`·`account`는 같은 종류+메시지 첫 줄+스택 첫 줄을 실행마다 한 번만 보내고, `connected`·`disconnect`·`transport`·`hitch`·`crash`는 일어날 때마다 보낸다. 실행당 40건이 넘으면 보내지 않는다. 접속 예외는 메뉴가 `LogException`으로 다시 찍으므로 그 로그 한 번은 건너뛴다. `[ErrorReport]`로 시작하는 자기 전송 실패 로그는 받지 않는다.
- 개인정보: 닉네임·플레이어 ID·IP는 넣지 않고 메시지·스택·직전 로그의 `C:\Users\<이름>`은 `<user>`로 바꾼다. 직전 로그에는 다른 코드가 찍은 문장이 그대로 들어가므로 Debug.Log에 닉네임·계정 정보를 찍지 않는다. 서버도 IP를 적지 않는다.
- 서버는 64 KB까지만 읽고 필드 길이를 검사한 뒤 받은 시각(`receivedAt`)을 붙여 `telemetry/errors/<UTC 날짜>.jsonl`에 한 줄씩 덧붙인다(`ErrorReportStore`). 하루 파일이 50 MB를 넘으면 429, 웹 Nginx가 IP당 분당 30건(버스트 20)으로 제한한다. 아래 내려받기 묶음에 같이 들어온다.

```sh
# 오늘 보고 종류별 개수(EC2)
python3 -c 'import sys,json,collections; print(collections.Counter(json.loads(l)["report"]["kind"] for l in sys.stdin))' < /home/ubuntu/game-server/telemetry/errors/$(date -u +%F).jsonl
```

## 서버에서 내려받기

```sh
# EC2
ls /home/ubuntu/game-server/telemetry/
tar czf ~/telemetry-$(date +%F).tgz -C /home/ubuntu/game-server telemetry
# 로컬
scp ubuntu@k15e107.p.ssafy.io:~/telemetry-YYYY-MM-DD.tgz .
```

## 확인 방법

- 로컬 호스트로 한 판 진행 → 결과 화면 뒤 `%USERPROFILE%/AppData/LocalLow/<회사>/<제품>/matchlogs/`에 `.jsonl.gz`가 생기는지, 첫 줄·`end` 줄을 확인한다.
- 업로드까지 보려면 `_uploadFromEditor`를 잠시 켜고 `_uploadUrl`을 로컬 백엔드(`http://localhost:8080/telemetry/matches`)로 바꾼 뒤 `backend/data/telemetry/`에 파일이 생기는지 본다. 확인 뒤 되돌린다.
- 부담: Profiler에서 `_enabled` 켬/끔으로 호스트 `MatchRecorder.Update` 시간과 GC Alloc을 비교한다.

## 탈출 랭킹 결과 (S15P31E107-413)

매치 로그와 별개로, 결과 화면이 뜰 때 **각 피어가 자기 결과 한 줄**을 `POST https://k15e107.p.ssafy.io/api/game/results`로 보낸다(`GameResultReporter`, 주소는 `MatchTelemetry.asset`의 `_resultUrl`). 에디터 판은 `_uploadFromEditor`를 따른다.

계정(S15P31E107-423): 사이트에 로그인한 채 GAME START로 켜면 `PlayerAccount`가 실행 코드를 세션 토큰으로 바꿔 `PlayerPrefs`(`AccountToken`)에 저장하고, 다음 실행부터는 그 토큰을 `/auth/me`로 확인한다. 로그인하면 결과에 `Authorization: Bearer`를 붙이고 닉네임은 계정 닉네임으로 고정된다(로비에서 바꿀 수 없다). 토큰이 없거나 만료면 게스트 `guest` + PC마다 고정된 4자리 번호(`GuestNumber`)이고, 결과는 사이트 전적에는 보이지만 랭킹·개인 전적에는 들어가지 않는다. 에디터는 항상 게스트다.

- 판 ID: 서버가 결과 RPC(`ElevatorSync.ShowResultsRpc`)에 GUID를 실어 보낸다. 같은 판·같은 플레이어는 백엔드가 한 번만 센다.
- 게임 ID(`runId`, 1.0.7부터): `RoundContinuation.RunId`. 성공해서 다음 단계로 이어지는 동안 같고, 실패·방 나가기(`RoundContinuation.Clear`) 뒤 새로 만든다. 사이트 전적이 단계들을 한 게임으로 묶는다. 단계는 `difficulty`(= `MissionDirector.Difficulty`)다.
- 플레이어 ID: 이 PC의 `PlayerPrefs["RankingPlayerId"]`에 한 번 만든 GUID. Unity 익명 로그인 ID는 실행마다 프로필을 새로 만들어(`NetworkSession`) 매번 바뀌므로 쓰지 않는다. PlayerPrefs를 지우면 새 사람으로 센다.
- 보내는 값: 닉네임(없으면 `작업자`), 방장 여부(1.0.7부터, 사이트 전적 대표), 탈출 여부, 결과 종류(`escaped`·`dead`·`leftBehind`), 인원, 난이도, 판 길이(게임 씬을 연 뒤 초), 완료·목표 미션 수, 게임 버전. 1.0.8부터 개인 기록(S15P31E107-439): `missionsDone`(그 사람이 조작해 끝낸 미션 수, 서버 `MissionDirector.CompletionsBy`를 결과 RPC의 `RoundPlayerResult.MissionsDone`으로 받음), `hits`(그 단계에서 받은 피격 누적, 회복·부활로 체력 칸이 0이 돼도 이어서 셈, S15P31E107-447), `survivalSeconds`(살아 있던 시간, 재세동기로 부활하면 이어서 더함), `distance`(살아 있는 동안 걸은 m, 한 프레임 1 m 넘는 순간이동 제외), `callSeconds`(그 사람이 든 부스가 통화 중인 시간). 모두 서버가 `RoundStats`로 전원을 재고 결과 RPC의 `RoundPlayerResult`에 실어 보내며, 각 피어는 자기 줄을 그대로 올린다. S15P31E107-462부터 `mimicked`·`chased`(괴물에게 흉내·추격당한 횟수)·`diedInCall`·`revived`(재세동기로 살아난 횟수, `PlayerHealth.RevivedBy`)·`revives`(살린 횟수)·`deaths`(그 단계에서 죽은 횟수)와 받은 칭호 `titles`(`RoundTitleKind` 이름 배열, 결과 화면과 같은 `RoundTitles.Compute`)도 올린다.
- 랭킹 화면은 지금 탈출 횟수 순이다. 산정 방식을 바꾸면 백엔드 `game_results` 원본으로 지난 기록을 다시 계산한다.
- 조작 방지: 요청 헤더 `X-Game-Key`(`_resultKey`, 백엔드 `app.game.result-key`와 같은 값), 말이 안 되는 결과 거절, 같은 플레이어 30초 간격, IP당 분당 10회. exe를 뜯으면 키가 보이므로 쉬운 조작만 막는다. 자세한 규칙은 `backend/README.md`.
