# 배포

`develop`에 머지되면 GitLab CI가 EC2의 Docker Compose 프로젝트 `game-server`에 백엔드와 게임 소개 사이트를 자동 배포한다.
`master`에 머지되면 웹은 다시 배포하지 않고, CI `game-release`·`game-release-pack`이 같은 러너에서 Unity Windows 빌드 → Velopack 패키징 → `downloads/` 업로드를 한다([Velopack 문서](velopack.md#master-자동-배포-game-release)).

## 흐름

1. `backend-verify`(`.gitlab-ci.yml`)가 `test bootJar`로 실행 JAR를 만든다.
2. `deploy-backend`가 그 JAR로 `backend/Dockerfile` 이미지를 빌드한다. 태그는 `game-backend:<짧은 SHA>`와 `game-backend:latest`.
3. `deploy/compose.yaml`을 서버 `/home/ubuntu/game-server/compose.yaml`로 복사하고 `docker compose up -d`를 실행한다.
4. 백엔드 컨테이너 안에서 `http://localhost:8080/actuator/health`가 `UP`이면 성공, 60초 안에 안 되면 실패하고 컨테이너 로그를 출력한다.

`backend/`, `deploy/`, `.gitlab-ci.yml`이 바뀐 `develop` 푸시에서만 실행한다. GitLab 파이프라인 화면에서 수동 실행도 된다.

사이트도 같은 흐름이다. `frontend-verify`가 `npm ci`·lint·`npm run build`로 `dist/`를 만들고, `deploy-frontend`가 `frontend/Dockerfile`(`nginx:1.27-alpine` + `dist/` + `frontend/nginx/default.conf`)로 `game-web:<짧은 SHA>` 이미지를 만들어 `web` 서비스만 교체한 뒤 `http://localhost/` 응답을 확인한다. `frontend/`, `deploy/`, `.gitlab-ci.yml`이 바뀐 `develop` 푸시에서 실행한다.
머지 전 MR 파이프라인에서는 `backend-verify`(테스트·JAR)·`backend-image-check`(이미지 빌드만), `frontend-verify`(lint·빌드)·`frontend-image-check`가 자동으로 돌며, GitLab 설정 **Settings → Merge requests → Pipelines must succeed**를 켜 두면 실패한 MR은 머지할 수 없다.
이 설정 때문에 파이프라인이 아예 없는 MR은 머지 버튼이 열리지 않는다. 그래서 `mr-check` 작업이 모든 MR에서 몇 초간 돌아 파이프라인을 만든다. Unity만 바꾼 MR은 이 작업 하나만 보이면 정상이다.

## 서버 구성(EC2)

```text
/home/ubuntu/game-server/
  compose.yaml            CI가 deploy/compose.yaml 로 덮어쓴다. 서버에서 직접 고치지 않는다
  postgres_password.txt   PostgreSQL 비밀번호(저장소에 없음, Docker secret)
  .env                    ADMIN_PASSWORD=<관리자 비밀번호>(저장소에 없음). 백엔드 첫 시작 때 admin@phonebooth.com 관리자를 만든다
  backups/                DB 백업
  host-nginx/             CI가 deploy/host-nginx/ 를 복사. 호스트 Nginx 스니펫 원본
  telemetry/              게임 호스트가 올린 매치 로그(<UTC 날짜>/*.jsonl.gz)와 게임 오류 보고(errors/<UTC 날짜>.jsonl). compose가 backend 컨테이너에 연결한다
  downloads/              게임 설치본(Velopack Setup.exe·패키지·releases.win.json). root 소유. https://k15e107.p.ssafy.io/downloads/<파일명> 으로 내려받는다
  frontend-dist/          예전 자리. 사이트는 이미지에 포함되므로 쓰지 않는다
```

- `db`: `postgres:18`, DB `game`, 사용자 `game_admin`, 데이터는 볼륨 `game-server_pg_data`. 포트는 호스트에 열지 않고 compose 네트워크 안에서만 접근한다.
- `backend`: 호스트 `127.0.0.1:8080` → 컨테이너 8080. 서버 밖에서는 접속할 수 없고 `/api/`(호스트 Nginx → `web` → `backend:8080`)로만 들어온다. `db` 헬스체크 통과 후 시작한다. `DB_HOST`·`DB_PORT`·`DB_NAME`·`DB_USER`·`DB_PASSWORD_FILE` 환경 변수를 받는다(현재 코드는 아직 읽지 않는다).
- `web`: `127.0.0.1:8081` → 컨테이너 80. 컨테이너 안 Nginx가 사이트를 서빙하고 `/downloads/`는 서버 `downloads/` 폴더, `/api/`는 `backend:8080`으로 넘긴다(`frontend/nginx/default.conf`).
- **호스트 Nginx**(EC2에 직접 설치, Certbot으로 `k15e107.p.ssafy.io` HTTPS): 80·443을 받아 `/`를 `127.0.0.1:8081`로 넘긴다. 설정은 `deploy/host-nginx/game-web.conf`를 `/etc/nginx/snippets/`에 두고 `sites-available/default`의 `location /` 블록을 `include snippets/game-web.conf;`로 바꾼 것이다. 사이트 주소는 `https://k15e107.p.ssafy.io/`, 백엔드는 `https://k15e107.p.ssafy.io/api/`.
- GitLab Runner는 컨테이너(`gitlab-runner`, 태그 `backend-linux`)다. `/etc/gitlab-runner/config.toml`의 `[runners.docker]`에 다음 볼륨이 있어야 배포 작업이 호스트 도커와 서버 폴더를 쓸 수 있다.

```toml
volumes = ["/var/run/docker.sock:/var/run/docker.sock", "/home/ubuntu/game-server:/home/ubuntu/game-server", "/cache"]
```

- 보안 그룹: 80·443(호스트 Nginx)만 연다. 8080·8081은 `127.0.0.1`에만 묶여 외부에서 닫혀 있다. 게임 클라이언트(매치 로그)와 사이트는 모두 `https://k15e107.p.ssafy.io/api/`를 쓴다. Docker가 연 포트는 ufw 규칙을 건너뛰므로 포트를 닫을 때는 compose의 `ports`를 `127.0.0.1:`로 묶는다.
- 배포 작업은 호스트 도커 소켓을 쓰므로 CI 작업이 서버의 모든 컨테이너를 제어할 수 있다. 러너는 이 프로젝트 전용으로 둔다.

### 호스트 Nginx 설치(한 번)

```sh
sudo cp /etc/nginx/sites-available/default /etc/nginx/sites-available/default.bak
sudo cp /home/ubuntu/game-server/host-nginx/game-web.conf /etc/nginx/snippets/game-web.conf
sudo perl -0pi -e 's/location \/ \{[^}]*\}/include snippets\/game-web.conf;/g' /etc/nginx/sites-available/default
sudo nginx -t && sudo systemctl reload nginx
```

`deploy-frontend`가 `deploy/host-nginx/`를 서버 `host-nginx/`로 복사해 두므로 스니펫은 거기서 가져온다. 스니펫 내용을 바꾸면 위 두 번째 줄부터 다시 실행한다.

## 수동 배포·확인·되돌리기

서버에서 실행한다(`docker` 앞에 `sudo`가 필요할 수 있다).

```sh
cd /home/ubuntu/game-server
docker compose ps                                   # 상태
docker compose logs -f backend                      # 백엔드 로그
curl -s http://127.0.0.1:8080/actuator/health       # "status":"UP" 포함. 시작에 40초 넘게 걸릴 수 있다
docker image ls game-backend game-web               # 배포된 이미지 태그(짧은 SHA)
BACKEND_IMAGE=game-backend:<짧은 SHA> docker compose up -d --no-deps backend   # 백엔드 되돌리기
WEB_IMAGE=game-web:<짧은 SHA> docker compose up -d --no-deps web               # 사이트 되돌리기
```

`docker compose up -d`는 `compose.yaml`과 같은 폴더에서 실행해야 `postgres_password.txt` secret을 찾는다.

## 베타 exe 열고 닫기 (S15P31E107-392)

게임 exe는 시작화면이 처음 열릴 때 `https://k15e107.p.ssafy.io/api/game/status`를 5초 안에 확인한다. 응답이 `{"open":true}`가 아니면(서버 꺼짐·404·`false`) 다시 시도·게임 종료 버튼만 있는 화면으로 막는다. 이미 시작한 판은 확인하지 않고, 에디터에서는 건너뛴다(`BetaServerGate`).

베타를 닫을 때는 사이트를 끄지 않고 서버 폴더 `.env`에 `GAME_OPEN=false`를 넣은 뒤 백엔드만 다시 띄운다. 다시 열 때는 `true`로 바꾼다.

```sh
cd /home/ubuntu/game-server
echo "GAME_OPEN=false" | sudo tee -a .env          # 이미 줄이 있으면 직접 고친다
sudo docker compose up -d --no-deps backend
curl -s https://k15e107.p.ssafy.io/api/game/status  # {"open":false}
```

주의: EC2나 백엔드가 내려가 있는 동안(배포 중 재시작 40초 포함)에는 모든 베타 exe가 시작화면에서 막힌다. Mono 빌드라 코드를 고친 exe는 막을 수 없는 간단한 잠금이다.

## 로컬에서 같은 이미지 만들기

Docker Desktop이 필요하다. 평소 개발은 `./gradlew bootRun`·`npm run dev`로 충분하다.

```sh
cd frontend
npm run build
docker build -t game-web:local .
docker run --rm -p 8081:80 game-web:local      # http://localhost:8081
```

```sh
cd backend
./gradlew bootJar
docker build -t game-backend:local .
docker run --rm -p 8080:8080 game-backend:local
```
