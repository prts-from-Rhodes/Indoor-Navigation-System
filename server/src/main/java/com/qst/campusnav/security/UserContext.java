package com.qst.campusnav.security;

import com.qst.campusnav.common.BusinessException;
import lombok.AllArgsConstructor;
import lombok.Data;

/**
 * 当前登录用户上下文（基于 ThreadLocal，请求结束由拦截器清理）。
 */
public final class UserContext {

    /**
     * 角色常量：严格对齐《需求分析与系统设计 v4》2.1.1 与 3.2.2 的口径。
     * <p>1 管理员 / 2 学生 / 3 老师。文档在多处（角色表、关系模式、部署与身份设计）
     * 重复了这一映射，前后端必须以它为准。</p>
     */
    public static final int ROLE_ADMIN = 1;
    public static final int ROLE_STUDENT = 2;
    public static final int ROLE_TEACHER = 3;

    private static final ThreadLocal<CurrentUser> HOLDER = new ThreadLocal<>();

    private UserContext() {
    }

    public static void set(CurrentUser user) {
        HOLDER.set(user);
    }

    public static CurrentUser get() {
        return HOLDER.get();
    }

    /**
     * 取当前用户，未登录时抛 401。
     */
    public static CurrentUser require() {
        CurrentUser user = HOLDER.get();
        if (user == null) {
            throw BusinessException.unauthorized("未登录或登录已过期");
        }
        return user;
    }

    public static Long userId() {
        return require().getUserId();
    }

    /**
     * 要求管理员身份，否则 403。
     */
    public static CurrentUser requireAdmin() {
        CurrentUser user = require();
        if (!Integer.valueOf(ROLE_ADMIN).equals(user.getRole())) {
            throw BusinessException.forbidden("该操作仅管理员可执行");
        }
        return user;
    }

    public static void clear() {
        HOLDER.remove();
    }

    @Data
    @AllArgsConstructor
    public static class CurrentUser {
        private Long userId;
        private String username;
        private Integer role;
    }
}
