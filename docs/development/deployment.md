# 백엔드 배포

`develop`에 머지되면 GitLab CI가 EC2의 Docker Compose 프로젝트 `game-server`에 백엔드를 자동 배포한다.
프런트엔드 서빙과 DB 연결 코드는 아직 없다(후속 티켓).

## 흐름

1. `backend-verify`(`.gitlab-ci.yml`)가 `test bootJar`로 실행 JAR를 만든다.
2. `deploy-backend`가 그 JAR로 `backend/Dockerfile` 이미지를 빌드한다. 태그는 `game-backend:<짧은 SHA>`와 `game-backend:latest`.
3. `deploy/compose.yaml`을 서버 `/home/ubuntu/game-server/compose.yaml`로 복사하고 `docker compose up -d`를 실행한다.
4. 백엔드 컨테이너 안에서 `http://localhost:8080/actuator/health`가 `UP`이면 성공, 60초 안에 안 되면 실패하고 컨테이너 로그를 출력한다.

`backend/`, `deploy/`, `.gitlab-ci.yml`이 바뀐 `develop` 푸시에서만 실행한다. GitLab 파이프라인 화면에서 수동 실행도 된다.
머지 전 MR 파이프라인에서는 `backend-verify`(테스트·JAR)와 `backend-image-check`(이미지 빌드만)가 자동으로 돌며, GitLab 설정 **Settings → Merge requests → Pipelines must succeed**를 켜 두면 실패한 MR은 머지할 수 없다.

## 서버 구성(EC2)

```text
/home/ubuntu/game-server/
  compose.yaml            CI가 deploy/compose.yaml 로 덮어쓴다. 서버에서 직접 고치지 않는다
  postgres_password.txt   PostgreSQL 비밀번호(저장소에 없음, Docker secret)
  backups/                DB 백업
  frontend-dist/          프런트 정적 파일 자리(아직 미사용)
```

- `db`: `postgres:18`, DB `game`, 사용자 `game_admin`, 데이터는 볼륨 `game-server_pg_data`. 포트는 호스트에 열지 않고 compose 네트워크 안에서만 접근한다.
- `backend`: 호스트 8080 → 컨테이너 8080. `db` 헬스체크 통과 후 시작한다. `DB_HOST`·`DB_PORT`·`DB_NAME`·`DB_USER`·`DB_PASSWORD_FILE` 환경 변수를 받는다(현재 코드는 아직 읽지 않는다).
- GitLab Runner는 컨테이너(`gitlab-runner`, 태그 `backend-linux`)다. `/etc/gitlab-runner/config.toml`의 `[runners.docker]`에 다음 볼륨이 있어야 배포 작업이 호스트 도커와 서버 폴더를 쓸 수 있다.

```toml
volumes = ["/var/run/docker.sock:/var/run/docker.sock", "/home/ubuntu/game-server:/home/ubuntu/game-server", "/cache"]
```

- 보안 그룹: 8080 인바운드를 연다. Nginx로 80/443에 합치면 8080은 닫는다.
- 배포 작업은 호스트 도커 소켓을 쓰므로 CI 작업이 서버의 모든 컨테이너를 제어할 수 있다. 러너는 이 프로젝트 전용으로 둔다.

## 수동 배포·확인·되돌리기

서버에서 실행한다(`docker` 앞에 `sudo`가 필요할 수 있다).

```sh
cd /home/ubuntu/game-server
docker compose ps                                   # 상태
docker compose logs -f backend                      # 백엔드 로그
curl -s http://localhost:8080/actuator/health       # {"status":"UP"}
docker image ls game-backend                        # 배포된 이미지 태그(짧은 SHA)
BACKEND_IMAGE=game-backend:<짧은 SHA> docker compose up -d backend   # 이전 이미지로 되돌리기
```

`docker compose up -d`는 `compose.yaml`과 같은 폴더에서 실행해야 `postgres_password.txt` secret을 찾는다.

## 로컬에서 같은 이미지 만들기

Docker Desktop이 필요하다. 평소 개발은 `./gradlew bootRun`으로 충분하다.

```sh
cd backend
./gradlew bootJar
docker build -t game-backend:local .
docker run --rm -p 8080:8080 game-backend:local
```
