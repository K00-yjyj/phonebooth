package com.ssafy.backend;

import org.springframework.beans.TypeMismatchException;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatusCode;
import org.springframework.http.ProblemDetail;
import org.springframework.http.ResponseEntity;
import org.springframework.http.converter.HttpMessageNotReadableException;
import org.springframework.web.HttpMediaTypeNotSupportedException;
import org.springframework.web.HttpRequestMethodNotSupportedException;
import org.springframework.web.bind.MissingServletRequestParameterException;
import org.springframework.web.bind.annotation.RestControllerAdvice;
import org.springframework.web.context.request.WebRequest;
import org.springframework.web.multipart.MaxUploadSizeExceededException;
import org.springframework.web.multipart.support.MissingServletRequestPartException;
import org.springframework.web.servlet.mvc.method.annotation.ResponseEntityExceptionHandler;
import org.springframework.web.servlet.resource.NoResourceFoundException;

/**
 * 프레임워크가 직접 만드는 오류(형식이 틀린 주소 값, 읽을 수 없는 본문, 너무 큰 파일 등)의 detail을 사이트가 그대로 보여 줄 수 있는 한국어로 바꾼다. 컨트롤러가
 * ResponseStatusException으로 넘긴 한국어 사유는 건드리지 않는다.
 */
@RestControllerAdvice
public class ApiExceptionHandler extends ResponseEntityExceptionHandler {
    @Override
    protected ResponseEntity<Object> handleExceptionInternal(
            Exception ex,
            Object body,
            HttpHeaders headers,
            HttpStatusCode statusCode,
            WebRequest request) {
        // 일부 처리기는 body를 비워 넘기고 super가 ProblemDetail을 만든다. 만들어진 뒤에 detail만 바꾼다.
        ResponseEntity<Object> response =
                super.handleExceptionInternal(ex, body, headers, statusCode, request);
        String detail = koreanDetail(ex);
        if (detail != null
                && response != null
                && response.getBody() instanceof ProblemDetail problem) {
            problem.setDetail(detail);
        }
        return response;
    }

    private static String koreanDetail(Exception ex) {
        if (ex instanceof TypeMismatchException) {
            return "주소나 입력값의 형식이 올바르지 않습니다.";
        }
        if (ex instanceof HttpMessageNotReadableException) {
            return "요청 내용을 읽지 못했습니다. 입력값을 확인해 주세요.";
        }
        if (ex instanceof MaxUploadSizeExceededException) {
            return "파일이 너무 큽니다. 이미지는 5MB 이하만 올릴 수 있습니다.";
        }
        if (ex instanceof MissingServletRequestParameterException
                || ex instanceof MissingServletRequestPartException) {
            return "필요한 입력값이 빠졌습니다.";
        }
        if (ex instanceof HttpRequestMethodNotSupportedException) {
            return "지원하지 않는 요청입니다.";
        }
        if (ex instanceof HttpMediaTypeNotSupportedException) {
            return "지원하지 않는 요청 형식입니다.";
        }
        if (ex instanceof NoResourceFoundException) {
            return "요청한 주소를 찾을 수 없습니다.";
        }
        return null;
    }
}
