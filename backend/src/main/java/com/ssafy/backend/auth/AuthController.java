package com.ssafy.backend.auth;

import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestHeader;
import org.springframework.web.bind.annotation.ResponseStatus;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.server.ResponseStatusException;

@RestController
public class AuthController {
    private static final String BEARER = "Bearer ";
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
        return service.findUser(token(header))
                .orElseThrow(
                        () -> new ResponseStatusException(HttpStatus.UNAUTHORIZED, "로그인이 필요합니다."));
    }

    @PostMapping("/auth/logout")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void logout(
            @RequestHeader(value = HttpHeaders.AUTHORIZATION, required = false) String header) {
        service.logout(token(header));
    }

    private static String token(String header) {
        return header != null && header.startsWith(BEARER)
                ? header.substring(BEARER.length())
                : null;
    }
}
