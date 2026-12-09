package com.qst.campusnav.common;

import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;

import java.util.Map;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

/**
 * 统一响应体单元测试：锁定 success / code / msg / data 四段约定，
 * 避免后续改动破坏前端解析逻辑。
 */
class ResultTest {

    @Test
    @DisplayName("成功响应：success = true，code = 0，msg = ok，携带数据")
    void okCarriesData() {
        Result<Map<String, Object>> result = Result.ok(Map.of("navId", 1));

        assertTrue(result.isSuccess());
        assertEquals(0, result.getCode());
        assertEquals("ok", result.getMsg());
        assertEquals(1, ((Map<?, ?>) result.getData()).get("navId"));
    }

    @Test
    @DisplayName("无数据的成功响应：data 为 null")
    void okWithoutData() {
        Result<Void> result = Result.ok();

        assertTrue(result.isSuccess());
        assertEquals(0, result.getCode());
        assertNull(result.getData());
    }

    @Test
    @DisplayName("失败响应：success = false，code 与 HTTP 状态码对齐，data 为 null")
    void failCarriesCode() {
        Result<Void> result = Result.fail(409, "该 POI 已停用");

        assertFalse(result.isSuccess());
        assertEquals(409, result.getCode());
        assertEquals("该 POI 已停用", result.getMsg());
        assertNull(result.getData());
    }

    @Test
    @DisplayName("success 由 code 推导，任何非 0 码都不能是 true")
    void successDerivedFromCode() {
        for (int code : new int[]{400, 401, 403, 404, 405, 409, 500}) {
            assertFalse(Result.fail(code, "x").isSuccess(), "code=" + code + " 不应为成功");
        }
        assertTrue(Result.ok("自定义提示", null).isSuccess());
    }
}
