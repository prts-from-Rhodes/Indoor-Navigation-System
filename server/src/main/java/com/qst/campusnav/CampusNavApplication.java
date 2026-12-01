package com.qst.campusnav;

import org.mybatis.spring.annotation.MapperScan;
import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;

/**
 * 校园室内外一体化导航系统 - 服务端启动类
 *
 * @author 彭程
 */
@SpringBootApplication
@MapperScan("com.qst.campusnav.mapper")
public class CampusNavApplication {

    public static void main(String[] args) {
        SpringApplication.run(CampusNavApplication.class, args);
    }
}
