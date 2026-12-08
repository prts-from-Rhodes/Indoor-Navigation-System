package com.qst.campusnav.entity;

import lombok.Data;

import java.time.LocalDateTime;
import java.time.LocalTime;

/**
 * 排课 / 课表条目（t_schedule）。一条记录 = 某人某天某时段在某教室上某门课。
 */
@Data
public class Schedule {

    private Long id;

    /** 课表所属用户 */
    private Long userId;

    private Long courseId;

    /** 上课教室，关联 t_poi.id */
    private Long poiId;

    /** 星期：1 周一 … 7 周日 */
    private Integer weekDay;

    private LocalTime startTime;

    private LocalTime endTime;

    /** 教学周范围 */
    private Integer weekStart;

    private Integer weekEnd;

    private LocalDateTime createdAt;
}
