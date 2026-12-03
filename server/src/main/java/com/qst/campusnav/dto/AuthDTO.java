package com.qst.campusnav.dto;

import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import lombok.Data;

/**
 * 登录 / 注册相关 DTO。
 */
public class AuthDTO {

    @Data
    public static class LoginReq {
        @NotBlank(message = "用户名不能为空")
        private String username;

        @NotBlank(message = "密码不能为空")
        private String password;
    }

    @Data
    public static class RegisterReq {
        @NotBlank(message = "用户名不能为空")
        @Size(min = 3, max = 50, message = "用户名长度需在 3-50 之间")
        private String username;

        @NotBlank(message = "密码不能为空")
        @Size(min = 6, max = 64, message = "密码长度需在 6-64 之间")
        private String password;

        @Size(max = 50, message = "姓名过长")
        private String realName;

        /** 2 学生 / 3 老师（1 管理员不开放自助注册） */
        @NotNull(message = "角色不能为空")
        private Integer role;
    }
}
