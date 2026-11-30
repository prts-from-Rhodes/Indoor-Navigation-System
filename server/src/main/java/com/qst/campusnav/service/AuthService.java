package com.qst.campusnav.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.AuthDTO;
import com.qst.campusnav.entity.User;
import com.qst.campusnav.mapper.UserMapper;
import com.qst.campusnav.security.JwtUtil;
import com.qst.campusnav.vo.ApiVO;
import lombok.RequiredArgsConstructor;
import org.springframework.security.crypto.password.PasswordEncoder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDateTime;

/**
 * 认证服务：登录签发 JWT、注册。
 */
@Service
@RequiredArgsConstructor
public class AuthService {

    private final UserMapper userMapper;
    private final PasswordEncoder passwordEncoder;
    private final JwtUtil jwtUtil;

    public ApiVO.LoginVO login(AuthDTO.LoginReq req) {
        User user = userMapper.selectOne(new LambdaQueryWrapper<User>()
                .eq(User::getUsername, req.getUsername()));

        // 统一提示，避免枚举用户名
        if (user == null || !passwordEncoder.matches(req.getPassword(), user.getPassword())) {
            throw BusinessException.unauthorized("用户名或密码错误");
        }
        return buildLoginVO(user);
    }

    @Transactional
    public ApiVO.LoginVO register(AuthDTO.RegisterReq req) {
        if (!Integer.valueOf(1).equals(req.getRole())
                && !Integer.valueOf(2).equals(req.getRole())
                && !Integer.valueOf(3).equals(req.getRole())) {
            throw BusinessException.badRequest("角色取值只能为 1（学生）/ 2（教师）/ 3（管理员）");
        }

        Long exists = userMapper.selectCount(new LambdaQueryWrapper<User>()
                .eq(User::getUsername, req.getUsername()));
        if (exists != null && exists > 0) {
            throw BusinessException.conflict("用户名已存在：" + req.getUsername());
        }

        User user = new User();
        user.setUsername(req.getUsername());
        user.setPassword(passwordEncoder.encode(req.getPassword()));
        user.setRealName(req.getRealName());
        user.setRole(req.getRole());
        user.setCreatedAt(LocalDateTime.now());
        userMapper.insert(user);

        return buildLoginVO(user);
    }

    private ApiVO.LoginVO buildLoginVO(User user) {
        String token = jwtUtil.createToken(user.getId(), user.getUsername(), user.getRole());
        return ApiVO.LoginVO.builder()
                .token(token)
                .tokenType("Bearer")
                .expiresIn(jwtUtil.getExpireMillis() / 1000)
                .userId(user.getId())
                .username(user.getUsername())
                .realName(user.getRealName())
                .role(user.getRole())
                .build();
    }
}
