package com.qst.campusnav.controller;

import com.qst.campusnav.common.Result;
import com.qst.campusnav.dto.AuthDTO;
import com.qst.campusnav.service.AuthService;
import com.qst.campusnav.vo.ApiVO;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/**
 * 认证接口：登录、注册。两个接口不需要 token。
 */
@RestController
@RequestMapping("/auth")
@RequiredArgsConstructor
public class AuthController {

    private final AuthService authService;

    /**
     * 登录，返回 JWT。
     */
    @PostMapping("/login")
    public Result<ApiVO.LoginVO> login(@Valid @RequestBody AuthDTO.LoginReq req) {
        return Result.ok("登录成功", authService.login(req));
    }

    /**
     * 注册。role：2 学生 / 3 老师（1 管理员不开放自助注册）。
     */
    @PostMapping("/register")
    public Result<ApiVO.LoginVO> register(@Valid @RequestBody AuthDTO.RegisterReq req) {
        return Result.ok("注册成功", authService.register(req));
    }
}
