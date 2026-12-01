package com.qst.campusnav.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.AuthDTO;
import com.qst.campusnav.entity.User;
import com.qst.campusnav.mapper.UserMapper;
import com.qst.campusnav.security.JwtUtil;
import com.qst.campusnav.security.UserContext;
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
        // 设计文档 2.1.1：管理员(1) 由系统初始化/后台创建，不开放自助注册，
        // 否则任何人都能把自己注册成管理员，角色鉴权形同虚设。
        if (Integer.valueOf(UserContext.ROLE_ADMIN).equals(req.getRole())) {
            throw BusinessException.forbidden("管理员账号不开放自助注册");
        }
        if (!Integer.valueOf(UserContext.ROLE_STUDENT).equals(req.getRole())
                && !Integer.valueOf(UserContext.ROLE_TEACHER).equals(req.getRole())) {
            throw BusinessException.badRequest("角色取值只能为 2（学生）/ 3（老师）");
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
        user.setRoleType(req.getRole());
        user.setCreatedAt(LocalDateTime.now());
        try {
            userMapper.insert(user);
        } catch (org.springframework.dao.DuplicateKeyException e) {
            // 并发注册同名用户：上面的 count 校验拦不住，由 uk_user_username 兜底
            throw BusinessException.conflict("用户名已存在：" + req.getUsername());
        }

        return buildLoginVO(user);
    }

    private ApiVO.LoginVO buildLoginVO(User user) {
        String token = jwtUtil.createToken(user.getId(), user.getUsername(), user.getRoleType());
        return ApiVO.LoginVO.builder()
                .token(token)
                .tokenType("Bearer")
                .expiresIn(jwtUtil.getExpireMillis() / 1000)
                .userId(user.getId())
                .username(user.getUsername())
                .realName(user.getRealName())
                .role(user.getRoleType())
                .build();
    }
}
