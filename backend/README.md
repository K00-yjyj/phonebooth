# 백엔드

Java 21, Spring Boot 4.1.2, Gradle 기반의 Spring Web MVC 서버다.
Spring Initializr로 생성했으며, Gradle은 포함된 Wrapper로 실행한다.

## 실행

프로젝트 루트의 PowerShell에서 실행한다. JDK 21과 인터넷 연결이 필요하며,
첫 실행 시 Gradle과 의존성을 다운로드한다.

```powershell
cd backend
.\gradlew.bat bootRun
```

기본 주소는 `http://localhost:8080`이다. 아직 API가 없어 루트(`/`) 요청은 404를 반환하고, `/actuator/health`만 `{"status":"UP"}`을 돌려준다.
서버는 `Ctrl+C`로 종료한다.

macOS/Linux에서는 `sh ./gradlew bootRun`을 사용한다.

## 검증 및 빌드

```powershell
.\gradlew.bat test bootJar
```

실행 JAR은 `build/libs/backend-0.0.1-SNAPSHOT.jar`에 생성된다.
DB, 인증, Unity 연동 API는 각 기능을 구현할 때 추가한다.

## 배포

`develop` 머지 시 CI가 `Dockerfile`로 이미지를 만들어 EC2의 Docker Compose(`deploy/compose.yaml`)에 올린다.
서버 구성·수동 배포·되돌리기는 `docs/development/deployment.md`를 본다.

## 코드 검사

Spotless(google-java-format AOSP, 4칸)와 Checkstyle(`config/checkstyle/checkstyle.xml`)을 사용한다.

```powershell
.\gradlew.bat spotlessApply   # 포맷 자동 수정
.\gradlew.bat lint            # 포맷·규칙 검사 (컴파일 포함)
```

Git 훅이 커밋·푸시 때 같은 검사를 실행한다. 커밋 때는 자동 수정 후 재검사하고, 남은 오류가 있으면 중단한다.
푸시 훅은 `lint test`로 단위 테스트까지 로컬에서 실행한다. GitLab CI(`.gitlab-ci.yml`의 `backend-verify`)는 `backend/` 변경이 있는 MR과 `develop`·`master` 푸시에서 자동으로 `test bootJar`를 실행하고(MR에서는 Docker 이미지 빌드 확인도) 테스트 결과(JUnit)와 `build/libs/*.jar`를 1주일 보관한다. CI는 lint를 돌리지 않는다.
동작과 한계는 `docs/development/code-quality.md`의 Java·TypeScript 검사 절을 본다.
