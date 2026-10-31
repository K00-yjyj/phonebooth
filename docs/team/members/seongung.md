# Seongung

- 팀: UI
- Git 작성자: `문성웅`, `seongung33`

## 맡은 영역

- Spring Boot 백엔드: `backend/` (초기 설정 S15P31E107-328)
- 웹 프런트엔드(게임 소개 사이트): `frontend/` (린트 기반 S15P31E107-328, 앱 뼈대 333, 소개 페이지·배포 337)
- 미션·기믹: `Assets/_Project/Scripts/Missions/`, `Prefabs/Missions/`, `Data/Missions/`
- 네트워크 전반(세션·동기화): `Assets/_Project/Scripts/Networking/`
- 멀티 방 상세 구현: `Bootstrap`, `Lobby` 씬
- 로비 화면 UI: `Assets/_Project/Scripts/UI/LobbyView.cs`, `LobbyPlayerRow`·`ContractStampSlot` 프리팹
- 기믹 구현
- 사운드·음성: `Assets/_Project/Audio/`, `Assets/_Project/Scripts/Audio/`, `Assets/_Project/Scripts/Voice/`
- 협업 규칙 문서: `AGENTS.md`, `docs/development/team-agreements.md`, `.agents/skills/`
- 매치 로그 수집(괴물 학습 데이터): `Assets/_Project/Scripts/Telemetry/`, `backend/.../telemetry/` (S15P31E107-370)
- GitLab CI·EC2 백엔드 러너·배포: `.gitlab-ci.yml`, `deploy/`, `backend/Dockerfile` (S15P31E107-330, 331, 332, 336)

## 한 일

- S15P31E107-398 CI 게임 빌드(1.0.3)에서 바닥·벽·방이 안 보이던 문제 수정: 대문자 확장자 `.FBX` 289개·`.WAV` 5개가 Linux 러너에서 LFS 패턴(소문자)과 맞지 않아 포인터 파일로 빌드됨. `.gitattributes`에 대문자 패턴 추가, CI가 `git lfs pull` 후 모든 LFS 파일의 포인터 여부를 검사
- S15P31E107-397 시작 시 업데이트: 설치본이 켜질 때 새 버전이 있으면 `Bootstrap`에서 진행률 화면으로 받고 적용 후 새 버전으로 재시작(확인 10초 초과·실패 시 지금 버전), master 배포를 빌드(`game-release`)·패키징(`game-release-pack`, Ubuntu 24.04 zstd)으로 나눠 delta 패키지 복구
- S15P31E107-396 master 게임 자동 배포: CI `game-release`가 master 머지마다 기존 EC2 러너에서 GameCI 이미지로 Unity Windows(Mono) 빌드 → `vpk [win] pack`(delta 포함) → `downloads/` 업로드, master에서 웹 작업 제외, 작업 브랜치 수동 실행은 시험 모드(`tools/ci/game-release/`, `WindowsReleaseBuild`)
- S15P31E107-392 베타 exe 실행 서버 확인: 백엔드 `GET /game/status`(`app.game.open`, 서버 `.env` `GAME_OPEN`), 시작화면이 처음 열릴 때 확인해 응답 없음·닫힘이면 다시 시도·종료 화면으로 막는 `BetaServerGate`(에디터 제외)
- S15P31E107-385 플레이 테스트 오류 수정: 로비 설정 버튼(설정 씬 겹쳐 열기), 사망 시 안내 방송 중단·1분마다 생존 인원 안내, 숨소리를 복제된 스태미나로 판정해 관전 중 계속 들리던 문제와 달려야만 꺼지던 문제 수정(회복 45%에서 2초 페이드), 숫자 키로 배터리 칸을 골랐을 때만 손전등 재장전 안내·입력, PDA 완료 미션 표식을 확실히 어둡게(미션 탭은 큰 체크, 지도는 체크 없이 더 어둡게)(서유정 님 영역 `pda-map.md` 기준 변경)
- S15P31E107-395 설치 훅이 Unity에서 끝나지 않아 "설치가 부분적으로 성공했습니다" 창 뒤 약 1분 늦게 켜지던 문제 수정(`TerminateProcess(..., 0)`), 업로드를 `mv` 교체로 바꿔 받는 중 잘린 Setup.exe(Zip EOCD 오류) 방지, 1.0.2-beta.5 빌드(업로드·확인 전)
- S15P31E107-394 웹사이트만으로 설치·실행: 다운로드 버튼이 서버 Velopack 릴리스 목록에서 최신 버전·크기를 읽어 Setup.exe 연결, 설치·업데이트 때 `phonebooth://` 등록·제거 때 해제로 GAME START 실행, 설치본 시작 시 새 버전 자동 다운로드(다음 실행 적용), 브라우저 "앱 열기" 확인 창에서 다운로드 페이지로 튀던 문제 수정, 1.0.2-beta.2 배포
- S15P31E107-393 Velopack 설치본 첫 배포: develop 7d44a704(베타 서버 확인 포함) Windows 빌드를 `vpk pack`(PhoneBooth 1.0.2-beta.1)으로 Setup.exe·포터블 zip·업데이트 패키지로 만들어 EC2 `downloads/`에 업로드, 빌드·패키징·업로드 절차 문서화
- S15P31E107-382 Velopack Unity 적용 검증: netstandard2.0 `Velopack.dll`과 씬 이전 시작 처리(`VelopackStartup`), Windows 플레이어 컴파일·개발 빌드 실행에서 예외 없이 동작 확인, `docs/development/velopack.md`
- S15P31E107-379 회원가입 비밀번호 확인 입력(다르면 요청 없이 차단), 백엔드 8080을 서버 내부(`127.0.0.1`)에만 열어 외부 직접 접속 차단
- S15P31E107-367 자유게시판 글·댓글 좋아요(회원당 대상마다 한 번, `board_likes`)와 새로고침 없는 좋아요·댓글 갱신, 글 상세 가독성 정리, 본문 중간 이미지(끌어다 놓기·붙여넣기, `POST /board/images`), 미디어를 합친 갤러리(공식 스크린샷 + 회원 스크린샷·팬아트 업로드·분류·확대, `board_posts.category`·`image_name` 컬럼, `uploads` 볼륨), 게임 분위기 404 페이지
- S15P31E107-342 PHONE BOOTH 공식 사이트를 Tailwind CSS 4·React Router 포털 구조로 개편(계정 바·게임 시작 스킴 실행·키 비주얼·공지/업데이트/이벤트·소개·실제 스크린샷 갤러리·랭킹·가이드·다운로드·FAQ·로그인/회원가입 페이지, 메인 요약과 메뉴별 독립 경로·소식 상세·목록 페이지 이동), 공지/랭킹/메인 요약 JDBC 읽기 API·로컬 H2/배포 PostgreSQL 연결, `api`/`useApi`/`AuthProvider` 공용 계층과 백엔드 API 계약 문서화, 게임 UI 폰트·강조색, 목업 데이터 없음(빈 상태)
- S15P31E107-337 게임 소개 사이트 1차 페이지(소개·네 기둥·다운로드 준비 중·실행 환경, 게임 UI 색), `frontend/Dockerfile`·Nginx 설정(SPA·/downloads/·/api/), compose `web` 서비스, CI `frontend-verify`·`frontend-image-check`·`deploy-frontend`
- S15P31E107-336 백엔드 Docker Compose 배포와 역할 정리(로컬 훅 lint만, CI가 MR 테스트·이미지 빌드 게이트·배포): `backend/Dockerfile`, `deploy/compose.yaml`(기존 PostgreSQL `db` + `backend`), CI `deploy-backend`(develop 머지 시 이미지 빌드·compose up·health 확인), Actuator health와 테스트, `docs/development/deployment.md`
- S15P31E107-333 React 19·Vite 8·TypeScript 5.9 프런트엔드 앱 뼈대 생성, 기존 ESLint·Prettier와 통합, `npm run lint`·`build` 통과
- S15P31E107-332 백엔드 검사 로컬 우선: 푸시 훅이 `gradlew lint test`로 단위 테스트까지 실행하고 CI `backend-verify`는 lint 제외·MR 수동·develop 자동의 대체 실행으로 전환, 실패 테스트 푸시 차단 훅 테스트 추가
- S15P31E107-331 GitLab CI `backend-verify`: `backend/` 변경 MR·develop 푸시에서 `gradlew --no-daemon test bootJar` 실행(lint는 훅 전담), JUnit 보고서·JAR artifact 1주일 보관, LFS 본문 생략·Gradle 캐시, `runner-smoke`는 수동 전용으로 전환
- S15P31E107-330 GitLab CI 시작: EC2 백엔드 러너(backend-linux, docker, JDK 21) 실행만 확인하는 `runner-smoke` 작업 추가, Unity 빌드는 CI 제외
- S15P31E107-328 Spring Boot 백엔드 초기 설정(`backend/`, Java 21·Gradle)과 Java(Spotless·Checkstyle)·TypeScript(ESLint 10·Prettier) 린트를 Git 훅에 연결. 커밋 때 index 자동 수정·재검사, 푸시 때 바뀐 커밋만 검사, 훅 테스트 22개·Gradle lint·test·bootJar 통과 (React/Vite 앱은 아직 없음)
- S15P31E107-310 음성 전면 수정: 받은 목소리 증폭(사람별 기본 50% = 5배, 통화 상대 2배 더), 게임 중 멈춘 마이크 자동 재시작·기본 장치 고정, 재생 버퍼 0.25초 고정으로 예전 말소리 반복 재생 제거, 따라잡기 피치 최대 5%
- S15P31E107-297 빌드 테스트 전 수정: 손전등 방향 참조 연결, 참가 실패 안내, 게임 중 참가자는 시작 엘리베이터 시체·관전자, 전원 사망 시 결과 후 로비 복귀
- S15P31E107-296 전화기 화면을 열고 닫은 뒤 카메라 기울기가 남아 정면이 천장을 보던 문제 수정, 같은 유형(바꾼 값 미복구) 수정: 판 종료 뒤 로비·메뉴 커서 잠김, 관전 화면이 전화기 확대를 이어받음, 저장 안 한 설정 미리보기·마이크 값이 화면째 닫힐 때 남거나 사라짐
- S15P31E107-292 빌드·네트워크 전수검사 수정(배치 중 탈출 즉시 열림, 호스트 사망 후 괴물 음성 청각, 엘리베이터 층 어긋남·원격 호출, 이동 소음 RPC 주인 제한, 밸브 방향 검증, 중지 RPC 1회, 볼륨·핫바 판 간 초기화, 환풍구 에셋 빠진 스크립트)
- S15P31E107-129 시작 엘리베이터 탈출(목표 달성 후 닫기 버튼으로 출발, 3초 안 열기로 취소, 탑승한 산 사람만 탈출, 간단 결과 화면 후 로비 복귀)
- S15P31E107-271 발전기 수리 기믹(NavMesh 바닥에 부품 4개, 인벤토리로 줍기·끼우기, 3초 시동·기계 소음, 사망·퇴장 시 주변에 부품 흩뿌리기), 핫바 부품 아이콘
- S15P31E107-148 보안 코드 기믹(다른 층 단말기의 4자리 코드를 눈높이 키패드로 입력, 오입력 경보·잠김), 정보 교환형 공통 부모(InfoExchangeMission·InfoTerminal)로 밸브와 공용화
- S15P31E107-273 미션 무작위 배치(스테이지별 최대 미션 수·탈출 목표, 가중치 목록, 추가 자리 요청)와 탈출 목표 달성 시 시작 엘리베이터 다시 열기, 미션 추가 가이드(docs/development/missions.md)
- S15P31E107-269 밸브·압력 조절 기믹(다른 층 정보 단말기, 바퀴·배출 레버·확정 버튼, 오입력 경보·잠김, 정보 교환형 공통 주기)
- S15P31E107-142 미션 프레임워크(서버 스폰·완료 집계·난이도 SO·시간제한 배율)와 일반 수리 미션(E 홀드), 스폰 표시 공용화, 스캔에 닿은 미션 장치 은은한 빛(ScanGlow), 바닥 아이템 크기 확대(배터리 0.7·캔 1.8배)
- S15P31E107-257 전화부스 안 전화기를 Blender 모델(WallPhone)로 교체(머티리얼·텍스처 연결, 비콘 램프, 든 동안 수화기 숨김), 부스 안으로 들어갈 수 있게 충돌체·문 정리, 전화기 화면에 PDA 지도를 띄워 클릭으로 전화 걸기(부스 색: 파랑 가능·빨강 사용 중)
- Jira Task 연결 대기: 사망 후 조작 차단·자기 몸 2초 수직 관전·생존자 3인칭 관전(A/D 전환·마우스 좌우 회전), 생존자/사망자 음성 분리와 기존 에셋·설정 변경 MR 준비. Jira MCP 재인증 오류로 티켓·스프린트 연결은 미완료.
- S15P31E107-134 전화부스(스폰·수화기·벨·연결·통화 중 신호·자동 종료·소음), E키 상호작용 안내
- S15P31E107-231 게임 시작 로딩 화면(전원 로드 완료 시 동시 입장, 로딩 전용 카메라·페이드)
- S15P31E107-230 음성 입력 RNNoise 잡음 제거·WebRTC AEC3 울림 제거, 근거리 음성 25 m 곡선 감쇠
- S15P31E107-228 게임 중 ESC 메뉴(참가자별 음량·내 마이크 음량·전체 설정·방 나가기 확인)
- S15P31E107-226 키트 메시 Read/Write 자동 설정으로 NavMesh 굽기 오류·릴레이 끊김 수정
- S15P31E107-225 방·통로 기반 소리 전달(음성 먹먹함·문 방향, 괴물 청각)
- S15P31E107-132 전화 통화 음성 라우팅(StartCall/EndCall, 전화 음질, 사망 시 자동 종료)
- S15P31E107-159 사망자 전용 음성 채널(서버에서 생존자에게 차단)
- S15P31E107-131 UniVoice 근거리 3D 음성(15 m, 층 감쇠), 괴물 음성 소음 연결, 적응형 재생 버퍼
- S15P31E107-130 음성 채팅 UniVoice 선정·패키지 설치
- S15P31E107-106 서버 플레이어 스폰(Spot_1~4), 괴물 스폰·네트워크 동기화, 순찰 지점 생성, 엘리베이터 탑승자 네트워크 이동
- S15P31E107-122 로비 → Gameplay 씬 이동, 서버 시드로 모든 피어가 같은 맵 생성, 엘리베이터 동기화, NavMesh 서버 전용, SciFi Warehouse Kit 폴더 Git 제외
- S15P31E107-105 릴레이 기반 방 생성·참가 로비 구현
- S15P31E107-217 로비 계약서 READY 도장 이미지 적용
- S15P31E107-216 UI 폰트 고정 아틀라스 전환, 자동 생성 파일 git 정리
- S15P31E107-254 방 정원 Inspector 조정, 초과 자리 자동 서명·엘리베이터 스폰
- S15P31E107-252 Gameplay·Lobby 씬의 기본 Directional Light 제거(실내 전체 그림자 패스 제거)
- S15P31E107-244 플레이어 체력·사망 네트워크 동기화와 게임 씬 적용(NetworkPlayer 프리팹·HUD 피격 표시)
- S15P31E107-108 로비 계약서 UI와 서명 동기화, 영어 Special Elite 폰트, Frontend 씬 Play 시 Bootstrap 자동 시작
- S15P31E107-198 시작화면 방 만들기·참가를 네트워크 세션에 연결
- S15P31E107-197 기능 간 약속·임시 파일 관리 문서 추가
- S15P31E107-190, S15P31E107-192 Jira 연동·MR 규칙 정리
- 폴더 구조 설계, Git 규칙, Claude·Codex 공용 스킬과 MCP 설정
- S15P31E107-370 괴물 학습용 매치 로그: 호스트가 위치(평소 0.5초·추격 0.2초)·소음·괴물 상태·피격·사망·판 결과를 할당 없이 기록해 gzip으로 백엔드 `POST /telemetry/matches`에 자동 업로드(실패 시 다음 실행 재시도), 백엔드는 형식·1 MB·디스크 여유 확인 뒤 서버 `telemetry/` 파일로 저장
- S15P31E107-377 한영 UI 폰트 타자기 질감 적용: Special Elite와 어울리는 송명(OFL) 한글 고정 폰트 `Frontend-Korean-Typewriter`, SDF 침식·잉크 빠짐 TMP 셰이더(굵게·외곽선 지원, 작은 글자는 마모 생략), `FrontendFonts` 한국어 UI·Special Elite 재질·TMP 기본/전역 대체 폰트 연결
- S15P31E107-380 시설 안내 방송: 판 시작·다음 구역·미션 진행·탈출 개방·오입력·작업자 사망·마지막 생존자·탈출 성공/실패 9개 상황의 한영 대사와 자막, 코드 안내음(삐-치지직), 대본·성우 에셋 분리로 성우 교체, 모든 피어가 동기화된 상태로 각자 재생
- S15P31E107-384 안내 방송 임시 음성: Windows TTS 여성 음성(Heami·Zira)으로 9개 상황 한영 30개 클립 생성 후 링 모듈레이션·빗살 지연·저음질·대역 제한 기계음 처리, 진행 안내 완료 수별 1~7, 성우 에셋 교체로 연결(배포 전 교체 필요)
- S15P31E107-387 안내 방송 자막을 핫바 바로 위로 내리고 배경 상자 제거, 흰 글자·번진 검은 외곽선으로 가독성 확보(언어별 폰트 교체 후에도 외곽선 유지). 근거리 음성 층간·벽간 새는 문제 수정: 위층 사람이 아래층 방으로 잡히던 방 판정 버그, 벽·바닥 너머 음성 ×0.3·1 kHz 먹먹함, 열린 문 길이 더 크게 들리면 그쪽 사용
