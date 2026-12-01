package com.qst.campusnav.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableField;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import com.fasterxml.jackson.annotation.JsonIgnore;
import lombok.Data;

import java.time.LocalDateTime;

/**
 * 用户（t_user）。role_type：1 管理员 / 2 学生 / 3 老师。
 * <p>字段命名对齐《需求分析与系统设计》3.2.2。对外接口仍以 {@code role} 暴露，
 * 避免前端字段名被表结构牵着走。</p>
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

    /** 1 管理员 / 2 学生 / 3 老师 */
    @TableField("role_type")
    private Integer roleType;

    private LocalDateTime createdAt;
}
