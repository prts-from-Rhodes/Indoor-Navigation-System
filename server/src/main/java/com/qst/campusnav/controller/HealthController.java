package com.qst.campusnav.controller;

import com.qst.campusnav.common.Result;
import com.qst.campusnav.config.JacksonConfig;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

import java.time.LocalDateTime;
import java.time.format.DateTimeFormatter;
import java.util.LinkedHashMap;
import java.util.Map;

/**
 * 健康检查（无需登录），用于联调前确认服务起来没有。
 */
@RestController
public class HealthController {

    private static final DateTimeFormatter FMT = DateTimeFormatter.ofPattern(JacksonConfig.DATE_TIME_PATTERN);

    @GetMapping("/health")
    public Result<Map<String, Object>> health() {
        Map<String, Object> data = new LinkedHashMap<>();
        data.put("service", "campus-nav-server");
        data.put("status", "UP");
        data.put("time", LocalDateTime.now().format(FMT));
        return Result.ok(data);
    }
}
