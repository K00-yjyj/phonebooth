package com.ssafy.backend.site;

import java.util.List;

public record PageResponse<T>(
        List<T> items, int page, int size, long totalElements, long totalPages) {
    public static <T> PageResponse<T> of(List<T> items, int page, int size, long totalElements) {
        return new PageResponse<>(
                items, page, size, totalElements, (totalElements + size - 1) / size);
    }
}
