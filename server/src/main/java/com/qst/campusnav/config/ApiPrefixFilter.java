package com.qst.campusnav.config;

import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletRequestWrapper;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.core.Ordered;
import org.springframework.core.annotation.Order;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;

import java.io.IOException;

/**
 * 统一 API 前缀兼容层：把 {@code /api/**} 在进入 DispatcherServlet 之前剥掉 {@code /api}。
 *
 * <p>背景：接口手册约定网关前缀为 {@code /api}（如 {@code POST /api/auth/login}），
 * 而 Unity 客户端 {@code ApiClient.BaseUrl} 与既有探针脚本用的是裸路径（{@code /auth/login}）。
 * 两端都不能改坏，于是用一层过滤器同时兼容两种写法：</p>
 *
 * <pre>
 * POST /api/auth/login  →  内部按 /auth/login 处理
 * POST /auth/login      →  原样处理
 * </pre>
 *
 * <p>为什么用请求包装器而不是 {@code PathMatchConfigurer.addPathPrefix}：
 * 后者会改写 HandlerMapping 的注册路径，导致裸路径整体失效，只能二选一；
 * 包装器只改当前请求，两种路径可以长期共存。</p>
 *
 * <p>注意：登录拦截器的白名单 {@code WebConfig} 无需重复配置 {@code /api/...}，
 * 因为拦截器拿到的 request 已经被重写为剥掉前缀后的路径。</p>
 */
@Component
@Order(Ordered.HIGHEST_PRECEDENCE + 50)
public class ApiPrefixFilter extends OncePerRequestFilter {

    /** 对外约定的网关前缀 */
    private static final String PREFIX = "/api";

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response,
                                    FilterChain filterChain) throws ServletException, IOException {
        String contextPath = request.getContextPath();
        String uri = request.getRequestURI();
        String path = uri.startsWith(contextPath) ? uri.substring(contextPath.length()) : uri;

        boolean hasPrefix = path.equals(PREFIX) || path.startsWith(PREFIX + "/");
        if (!hasPrefix) {
            filterChain.doFilter(request, response);
            return;
        }

        String stripped = path.substring(PREFIX.length());
        if (stripped.isEmpty()) {
            stripped = "/";
        }

        filterChain.doFilter(new PrefixedRequestWrapper(request, stripped), response);
    }

    /**
     * 只改写路径相关的三个方法，其余（参数、头、body、参数映射）全部委托给原请求。
     */
    private static final class PrefixedRequestWrapper extends HttpServletRequestWrapper {

        private final String path;

        PrefixedRequestWrapper(HttpServletRequest request, String path) {
            super(request);
            this.path = path;
        }

        @Override
        public String getRequestURI() {
            return getContextPath() + path;
        }

        @Override
        public String getServletPath() {
            return path;
        }

        @Override
        public StringBuffer getRequestURL() {
            StringBuffer url = new StringBuffer();
            url.append(getScheme()).append("://").append(getServerName());
            int port = getServerPort();
            boolean defaultPort = ("http".equals(getScheme()) && port == 80)
                    || ("https".equals(getScheme()) && port == 443);
            if (!defaultPort) {
                url.append(':').append(port);
            }
            url.append(getContextPath()).append(path);
            return url;
        }
    }
}
