package com.qst.campusnav.config;

import com.fasterxml.jackson.datatype.jsr310.deser.LocalDateDeserializer;
import com.fasterxml.jackson.datatype.jsr310.deser.LocalDateTimeDeserializer;
import com.fasterxml.jackson.datatype.jsr310.deser.LocalTimeDeserializer;
import com.fasterxml.jackson.datatype.jsr310.ser.LocalDateSerializer;
import com.fasterxml.jackson.datatype.jsr310.ser.LocalDateTimeSerializer;
import com.fasterxml.jackson.datatype.jsr310.ser.LocalTimeSerializer;
import org.springframework.boot.autoconfigure.jackson.Jackson2ObjectMapperBuilderCustomizer;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

import java.time.format.DateTimeFormatter;
import java.util.TimeZone;

/**
 * 统一 JSON 时间格式，与 docs/API.md 的契约保持一致。
 * <p>Spring Boot 默认把 LocalDateTime 序列化成 ISO-8601（带 T 和纳秒），
 * Unity 端 JsonUtility / Newtonsoft 解析起来都别扭，这里统一成
 * {@code yyyy-MM-dd HH:mm:ss}，时间类型统一 {@code HH:mm:ss}。</p>
 */
@Configuration
public class JacksonConfig {

    public static final String DATE_TIME_PATTERN = "yyyy-MM-dd HH:mm:ss";
    public static final String DATE_PATTERN = "yyyy-MM-dd";
    public static final String TIME_PATTERN = "HH:mm:ss";

    @Bean
    public Jackson2ObjectMapperBuilderCustomizer campusNavJacksonCustomizer() {
        DateTimeFormatter dateTime = DateTimeFormatter.ofPattern(DATE_TIME_PATTERN);
        DateTimeFormatter date = DateTimeFormatter.ofPattern(DATE_PATTERN);
        DateTimeFormatter time = DateTimeFormatter.ofPattern(TIME_PATTERN);

        return builder -> {
            builder.serializers(
                    new LocalDateTimeSerializer(dateTime),
                    new LocalDateSerializer(date),
                    new LocalTimeSerializer(time));
            builder.deserializers(
                    new LocalDateTimeDeserializer(dateTime),
                    new LocalDateDeserializer(date),
                    new LocalTimeDeserializer(time));
            builder.simpleDateFormat(DATE_TIME_PATTERN);
            builder.timeZone(TimeZone.getTimeZone("Asia/Shanghai"));
        };
    }
}
