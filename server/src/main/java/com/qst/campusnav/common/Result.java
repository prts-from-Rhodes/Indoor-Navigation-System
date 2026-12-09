package com.qst.campusnav.common;

import lombok.Data;

import java.io.Serializable;

/**
 * 统一响应体（四段式，与联调手册对齐）。
 *
 * <pre>
 * {
 *   "success": true,     // 成功标志：仅当 code == 0 时为 true
 *   "code": 0,           // 业务码，与 HTTP 状态码保持一致
 *   "msg": "ok",         // 提示语
 *   "data": {}           // 业务数据
 * }
 * </pre>
 *
 * <p>兼容说明：早期客户端只读 code / msg / data，新增的 success 是纯增量字段，
 * 不影响既有解析逻辑。HTTP 状态码仍与 code 保持一致，客户端既有判断不用改。</p>
 *
 * @param <T> 业务数据类型
 */
@Data
public class Result<T> implements Serializable {

    /** 成功标志（冗余字段，便于客户端一次判断） */
    private boolean success;

    private int code;
    private String msg;
    private T data;

    public Result() {
    }

    public Result(int code, String msg, T data) {
        this.success = code == 0;
        this.code = code;
        this.msg = msg;
        this.data = data;
    }

    public static <T> Result<T> ok(T data) {
        return new Result<>(0, "ok", data);
    }

    public static <T> Result<T> ok() {
        return new Result<>(0, "ok", null);
    }

    public static <T> Result<T> ok(String msg, T data) {
        return new Result<>(0, msg, data);
    }

    public static <T> Result<T> fail(int code, String msg) {
        return new Result<>(code, msg, null);
    }
}
