package com.qst.campusnav.security;

import com.qst.campusnav.common.BusinessException;
import io.jsonwebtoken.Claims;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import lombok.RequiredArgsConstructor;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;
import org.springframework.util.StringUtils;
import org.springframework.web.servlet.HandlerInterceptor;

/**
 * 登录拦截器：校验 Authorization 头中的 JWT，解析后写入 UserContext。
 */
@Component
@RequiredArgsConstructor
public class AuthInterceptor implements HandlerInterceptor {

    private final JwtUtil jwtUtil;

    @Value("${campusnav.jwt.header:Authorization}")
    private String header;

    @Value("${campusnav.jwt.prefix:Bearer }")
    private String prefix;

    @Override
    public boolean preHandle(HttpServletRequest request, HttpServletResponse response, Object handler) {
        // 放行预检请求
        if ("OPTIONS".equalsIgnoreCase(request.getMethod())) {
            return true;
        }

        String raw = request.getHeader(header);
        if (!StringUtils.hasText(raw)) {
            throw BusinessException.unauthorized("缺少认证信息，请先登录");
        }

        String token = raw.startsWith(prefix) ? raw.substring(prefix.length()) : raw;
        Claims claims;
        try {
            claims = jwtUtil.parseToken(token.trim());
        } catch (Exception e) {
            throw BusinessException.unauthorized("登录已过期或 token 无效，请重新登录");
        }

        Long userId = Long.valueOf(claims.getSubject());
        String username = claims.get("username", String.class);
        Integer role = claims.get("role", Integer.class);
        UserContext.set(new UserContext.CurrentUser(userId, username, role));
        return true;
    }

    @Override
    public void afterCompletion(HttpServletRequest request, HttpServletResponse response,
                                Object handler, Exception ex) {
        UserContext.clear();
    }
}
