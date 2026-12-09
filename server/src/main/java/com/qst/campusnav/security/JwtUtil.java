package com.qst.campusnav.security;

import io.jsonwebtoken.Claims;
import io.jsonwebtoken.Jwts;
import io.jsonwebtoken.security.Keys;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;

import javax.crypto.SecretKey;
import java.nio.charset.StandardCharsets;
import java.util.Date;

/**
 * JWT 工具类：签发与解析。算法 HS256。
 */
@Component
public class JwtUtil {

    private final SecretKey key;
    private final long expireMillis;

    /**
     * 主构造器（Spring 注入）。
     *
     * @param expireHours   有效期（小时），默认 8，对齐联调手册
     * @param expireSeconds 有效期（秒）。大于 0 时优先于 expireHours，
     *                      仅供联调验证「token 过期」链路使用（如设 10 秒）
     */
    @Autowired
    public JwtUtil(@Value("${campusnav.jwt.secret}") String secret,
                   @Value("${campusnav.jwt.expire-hours:8}") long expireHours,
                   @Value("${campusnav.jwt.expire-seconds:0}") long expireSeconds) {
        this.key = Keys.hmacShaKeyFor(secret.getBytes(StandardCharsets.UTF_8));
        this.expireMillis = expireSeconds > 0 ? expireSeconds * 1000L : expireHours * 3600_000L;
    }

    /** 单元测试用：只指定小时数 */
    public JwtUtil(String secret, long expireHours) {
        this(secret, expireHours, 0L);
    }

    /**
     * 签发 token，载荷包含 userId / username / role。
     */
    public String createToken(Long userId, String username, Integer role) {
        Date now = new Date();
        return Jwts.builder()
                .subject(String.valueOf(userId))
                .claim("username", username)
                .claim("role", role)
                .issuedAt(now)
                .expiration(new Date(now.getTime() + expireMillis))
                .signWith(key)
                .compact();
    }

    /**
     * 解析 token，失败（签名不对/过期/格式错）抛异常，由拦截器转 401。
     */
    public Claims parseToken(String token) {
        return Jwts.parser()
                .verifyWith(key)
                .build()
                .parseSignedClaims(token)
                .getPayload();
    }

    public long getExpireMillis() {
        return expireMillis;
    }
}
