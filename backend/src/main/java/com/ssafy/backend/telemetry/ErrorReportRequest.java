package com.ssafy.backend.telemetry;

// 게임 ErrorReporter가 보내는 한 건. kind는 exception·error·assert(로그), connect·connected(접속 실패·성공),
// relay(프로토콜·지역 판정 이상), disconnect·transport(끊김), hitch(접속 중 긴 멈춤), crash(지난 실행 비정상 종료),
// update·account(업데이트·계정 확인 실패)이고 role은 host·client·server·offline.
// launchId는 게임을 켤 때마다 새로 만드는 값이라 같은 실행의 보고만 묶이고 사람은 알 수 없다(crash는 지난 실행의 값).
// uptime은 켠 뒤 지난 초다. protocol(DTLS·WSS)·region은 접속 성공에, seconds(접속에 걸린 또는 접속 뒤 지난 초)·rtt(ms)는
// 접속·끊김에, breadcrumbs(오류 직전 로그 첫 줄들)는 로그·crash에 붙는다.
public record ErrorReportRequest(
        String kind,
        String message,
        String stack,
        String version,
        String os,
        String scene,
        String role,
        String runId,
        String launchId,
        Integer uptime,
        String protocol,
        String region,
        Integer seconds,
        Integer rtt,
        String breadcrumbs) {}
