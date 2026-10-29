# CI(backend-verify)가 만든 실행 JAR만 얹는다. 빌드는 Gradle이 이미 했으므로 JDK가 아닌 JRE를 쓴다.
# 로컬에서 직접 만들려면 먼저 ./gradlew bootJar 를 실행한다.
FROM eclipse-temurin:21-jre
WORKDIR /app
COPY build/libs/*.jar app.jar
EXPOSE 8080
ENTRYPOINT ["java", "-jar", "/app/app.jar"]
