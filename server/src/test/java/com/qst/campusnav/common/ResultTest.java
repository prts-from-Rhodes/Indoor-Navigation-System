package com.qst.campusnav.common;

import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;

import java.util.Map;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNull;

/**
 * 统一响应体单元测试：锁定 code / msg / data 的约定，
 * 避免后续改动破坏前端解析逻辑。
 */
class ResultTest {

    @Test
    @DisplayName("成功响应：code = 0，msg = ok，携带数据")
    void okCarriesData() {
        Result<Map<String, Object>> result = Result.ok(Map.of("navId", 1));

        assertEquals(0, result.getCode());
        assertEquals("ok", result.getMsg());
        assertEquals(1, ((Map<?, ?>) result.getData()).get("navId"));
    }

    @Test
    @DisplayName("无数据的成功响应：data 为 null")
    void okWithoutData() {
        Result<Void> result = Result.ok();

        assertEquals(0, result.getCode());
        assertNull(result.getData());
    }

    @Test
    @DisplayName("失败响应：code 与 HTTP 状态码对齐，data 为 null")
    void failCarriesCode() {
        Result<Void> result = Result.fail(409, "该 POI 已停用");

        assertEquals(409, result.getCode());
        assertEquals("该 POI 已停用", result.getMsg());
        assertNull(result.getData());
    }
}
