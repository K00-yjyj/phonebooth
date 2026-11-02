package com.ssafy.backend.auth;

import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;

@RestController
public class AuthController {
    private final AuthService service;

    public AuthController(AuthService service) {
        this.service = service;
    }

    @PostMapping("/auth/signup")
    @ResponseStatus(HttpStatus.CREATED)
    public SessionResponse signup(@RequestBody SignupRequest request) {
        return service.signup(request.email(), request.nickname(), request.password());
    }

    @PostMapping("/auth/login")
    public SessionResponse login(@RequestBody LoginRequest request) {
        return service.login(request.email(), request.password());
    }

    @GetMapping("/auth/me")
    public AuthUser me(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header) {
        return service.requireUser(header);
    }

    // 사이트 GAME START가 로그인 상태면 받아 phonebooth://play?code= 로 게임에 넘긴다.
    @PostMapping("/auth/launch-code")
    public LaunchCode launchCode(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header) {
        return new LaunchCode(service.createLaunchCode(header));
    }

    // 게임이 실행 코드를 세션 토큰으로 바꾼다. 이후 게임은 이 토큰을 저장해 Authorization으로 쓴다.
    @PostMapping("/auth/launch-code/exchange")
    public SessionResponse exchangeLaunchCode(@RequestBody LaunchCode request) {
        return service.exchangeLaunchCode(request.code());
    }

    public record LaunchCode(String code) {}

    @PostMapping("/auth/logout")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void logout(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header) {
        service.logout(header);
    }
}
