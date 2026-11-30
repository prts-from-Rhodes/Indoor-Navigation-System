package com.qst.campusnav.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import com.fasterxml.jackson.annotation.JsonIgnore;
import lombok.Data;

import java.time.LocalDateTime;

/**
 * 用户（t_user）。role：1 学生 / 2 教师 / 3 管理员。
 */
@Data
@TableName("t_user")
public class User {

    @TableId(type = IdType.AUTO)
    private Long id;

    private String username;

    /** 密码摘要，按 BCrypt 存储，任何接口都不返回 */
    @JsonIgnore
    private String password;

    private String realName;

    private Integer role;

    private LocalDateTime createdAt;
}
