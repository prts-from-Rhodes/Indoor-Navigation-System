package com.qst.campusnav.entity;

import lombok.Data;

import java.math.BigDecimal;

/**
 * 课程（t_course）。为课表联动（UC-5）补充的表。
 */
@Data
public class Course {

    private Long id;

    /** 课程代码，唯一 */
    private String code;

    private String name;

    /** 授课教师，关联 t_user.id */
    private Long teacherId;

    private BigDecimal credit;
}
