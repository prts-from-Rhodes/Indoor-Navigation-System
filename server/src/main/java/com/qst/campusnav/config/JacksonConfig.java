package com.qst.campusnav.config;

import org.springframework.boot.jackson.autoconfigure.JsonMapperBuilderCustomizer;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import tools.jackson.core.JacksonException;
import tools.jackson.core.JsonGenerator;
import tools.jackson.core.JsonParser;
import tools.jackson.databind.DeserializationContext;
import tools.jackson.databind.SerializationContext;
import tools.jackson.databind.ValueDeserializer;
import tools.jackson.databind.ValueSerializer;
import tools.jackson.databind.module.SimpleModule;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.time.format.DateTimeFormatter;
import java.time.format.DateTimeFormatterBuilder;

/**
 * 统一 JSON 时间格式，与 docs/API.md 的契约保持一致。
 *
 * <p>Spring Boot 默认把 LocalDateTime 序列化成 ISO-8601（带 T 和纳秒），
 * Unity 端 JsonUtility / Newtonsoft 解析起来都别扭，这里统一成
 * {@code yyyy-MM-dd HH:mm:ss}，时间类型统一 {@code HH:mm:ss}。</p>
 *
 * <p>Spring Boot 4 起默认使用 Jackson 3（包名 {@code tools.jackson}），
 * 定制入口由 {@code Jackson2ObjectMapperBuilderCustomizer} 改为
 * {@code JsonMapperBuilderCustomizer}，序列化基类也由 {@code JsonSerializer}
 * 改名为 {@link ValueSerializer}，这里按新 API 注册自定义格式。</p>
 */
@Configuration
public class JacksonConfig {

    public static final String DATE_TIME_PATTERN = "yyyy-MM-dd HH:mm:ss";
    public static final String DATE_PATTERN = "yyyy-MM-dd";
    public static final String TIME_PATTERN = "HH:mm:ss";

    @Bean
    public JsonMapperBuilderCustomizer campusNavJsonCustomizer() {
        DateTimeFormatter dateTime = DateTimeFormatter.ofPattern(DATE_TIME_PATTERN);
        DateTimeFormatter date = DateTimeFormatter.ofPattern(DATE_PATTERN);
        DateTimeFormatter time = DateTimeFormatter.ofPattern(TIME_PATTERN);

        // 解析侧放宽：秒可以省略。课表导入与 Unity 端常传 "08:00"，
        // 接口契约允许 HH:mm，若按 HH:mm:ss 严格解析会直接抛 500。
        DateTimeFormatter dateTimeIn = new DateTimeFormatterBuilder()
                .appendPattern("yyyy-MM-dd HH:mm")
                .optionalStart().appendPattern(":ss").optionalEnd()
                .toFormatter();
        DateTimeFormatter timeIn = new DateTimeFormatterBuilder()
                .appendPattern("HH:mm")
                .optionalStart().appendPattern(":ss").optionalEnd()
                .toFormatter();

        return builder -> {
            SimpleModule module = new SimpleModule("campusNavTimeModule");

            module.addSerializer(LocalDateTime.class, new ValueSerializer<LocalDateTime>() {
                @Override
                public void serialize(LocalDateTime value, JsonGenerator gen, SerializationContext ctxt)
                        throws JacksonException {
                    gen.writeString(value.format(dateTime));
                }
            });
            module.addSerializer(LocalDate.class, new ValueSerializer<LocalDate>() {
                @Override
                public void serialize(LocalDate value, JsonGenerator gen, SerializationContext ctxt)
                        throws JacksonException {
                    gen.writeString(value.format(date));
                }
            });
            module.addSerializer(LocalTime.class, new ValueSerializer<LocalTime>() {
                @Override
                public void serialize(LocalTime value, JsonGenerator gen, SerializationContext ctxt)
                        throws JacksonException {
                    gen.writeString(value.format(time));
                }
            });

            module.addDeserializer(LocalDateTime.class, new ValueDeserializer<LocalDateTime>() {
                @Override
                public LocalDateTime deserialize(JsonParser p, DeserializationContext ctxt)
                        throws JacksonException {
                    String text = p.getString();
                    return text == null || text.isBlank() ? null : LocalDateTime.parse(text, dateTimeIn);
                }
            });
            module.addDeserializer(LocalDate.class, new ValueDeserializer<LocalDate>() {
                @Override
                public LocalDate deserialize(JsonParser p, DeserializationContext ctxt)
                        throws JacksonException {
                    String text = p.getString();
                    return text == null || text.isBlank() ? null : LocalDate.parse(text, date);
                }
            });
            module.addDeserializer(LocalTime.class, new ValueDeserializer<LocalTime>() {
                @Override
                public LocalTime deserialize(JsonParser p, DeserializationContext ctxt)
                        throws JacksonException {
                    String text = p.getString();
                    return text == null || text.isBlank() ? null : LocalTime.parse(text, timeIn);
                }
            });

            builder.addModule(module);
        };
    }
}
