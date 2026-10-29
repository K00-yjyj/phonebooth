package com.ssafy.backend.auth;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.ApplicationArguments;
import org.springframework.boot.ApplicationRunner;
import org.springframework.stereotype.Component;

/** schema.sql 적용 뒤 관리자 계정을 한 번 만든다. 비밀번호는 설정으로만 받는다. */
@Component
public class AdminAccountInitializer implements ApplicationRunner {
    private static final Logger LOG = LoggerFactory.getLogger(AdminAccountInitializer.class);
    private final AuthService service;
    private final String email;
    private final String password;

    public AdminAccountInitializer(
            AuthService service,
            @Value("${app.admin.email:}") String email,
            @Value("${app.admin.password:}") String password) {
        this.service = service;
        this.email = email;
        this.password = password;
    }

    @Override
    public void run(ApplicationArguments args) {
        if (email.isBlank() || password.isBlank()) {
            LOG.warn("관리자 이메일·비밀번호 설정이 없어 관리자 계정을 만들지 않습니다.");
            return;
        }
        try {
            if (service.createAdminIfMissing(email, password)) {
                LOG.info("관리자 계정을 만들었습니다: {}", email);
            }
        } catch (RuntimeException e) {
            // 닉네임 충돌 등으로 실패해도 사이트는 띄운다.
            LOG.error("관리자 계정을 만들지 못했습니다: {}", e.getMessage());
        }
    }
}
