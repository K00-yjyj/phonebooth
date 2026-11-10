package com.ssafy.backend.telemetry;

// 게임 ErrorReporter가 보내는 한 건. kind는 exception·error·assert·connect·disconnect, role은
// host·client·offline.
// launchId는 게임을 켤 때마다 새로 만드는 값이라 같은 실행의 보고만 묶이고 사람은 알 수 없다. uptime은 켠 뒤 지난 초다.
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
        Integer uptime) {}
