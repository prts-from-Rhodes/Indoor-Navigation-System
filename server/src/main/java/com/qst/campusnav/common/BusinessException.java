package com.qst.campusnav.common;

import lombok.Getter;

/**
 * 业务异常。code 与 HTTP 状态码对齐：400 参数/401 未认证/403 无权限/404 不存在/409 状态冲突。
 */
@Getter
public class BusinessException extends RuntimeException {

    private final int code;

    public BusinessException(int code, String msg) {
        super(msg);
        this.code = code;
    }

    public static BusinessException badRequest(String msg) {
        return new BusinessException(400, msg);
    }

    public static BusinessException unauthorized(String msg) {
        return new BusinessException(401, msg);
    }

    public static BusinessException forbidden(String msg) {
        return new BusinessException(403, msg);
    }

    public static BusinessException notFound(String msg) {
        return new BusinessException(404, msg);
    }

    public static BusinessException conflict(String msg) {
        return new BusinessException(409, msg);
    }
}
