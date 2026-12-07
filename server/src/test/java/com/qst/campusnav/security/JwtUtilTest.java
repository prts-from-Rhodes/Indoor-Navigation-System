package com.qst.campusnav.security;

import io.jsonwebtoken.Claims;
import io.jsonwebtoken.JwtException;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;

/**
 * JWT 签发与解析单元测试。不启动 Spring 容器。
 */
class JwtUtilTest {

    /** HS256 要求密钥不少于 256 位，这里 40 字节 */
    private static final String SECRET = "campus-nav-unit-test-secret-0123456789abcdef";

    @Test
    @DisplayName("签发的 token 能被解析回原始载荷")
    void createThenParse() {
        JwtUtil jwtUtil = new JwtUtil(SECRET, 2);

        String token = jwtUtil.createToken(7L, "admin", 3);
        Claims claims = jwtUtil.parseToken(token);

        assertEquals("7", claims.getSubject());
        assertEquals("admin", claims.get("username", String.class));
        assertEquals(3, claims.get("role", Integer.class));
        assertEquals(2 * 3600_000L, jwtUtil.getExpireMillis());
    }

    @Test
    @DisplayName("签名被篡改应解析失败")
    void tamperedTokenRejected() {
        JwtUtil jwtUtil = new JwtUtil(SECRET, 2);
        String token = jwtUtil.createToken(1L, "student", 2);

        // 改动签名末两位，签名校验必然失败
        String tampered = token.substring(0, token.length() - 2) + "aa";

        assertThrows(JwtException.class, () -> jwtUtil.parseToken(tampered));
    }

    @Test
    @DisplayName("换密钥签发的 token 不能通过校验")
    void foreignKeyRejected() {
        JwtUtil issuer = new JwtUtil(SECRET, 2);
        JwtUtil other = new JwtUtil("another-secret-key-for-campus-nav-0123456789", 2);

        String token = issuer.createToken(1L, "student", 2);

        assertThrows(JwtException.class, () -> other.parseToken(token));
    }
}
