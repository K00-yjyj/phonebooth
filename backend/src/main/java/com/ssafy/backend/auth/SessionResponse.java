package com.ssafy.backend.auth;

public record SessionResponse(String token, AuthUser user) {}
