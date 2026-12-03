package com.qst.campusnav.dto;

import jakarta.validation.Valid;
import jakarta.validation.constraints.DecimalMax;
import jakarta.validation.constraints.DecimalMin;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotEmpty;
import jakarta.validation.constraints.Size;
import lombok.Data;

import java.math.BigDecimal;
import java.util.List;

/**
 * 课程导入 DTO（UC-4 管理地图 · 课程导入）。
 * <p>教务通常一次导入一整学期的课程目录，因此接口按「批量 + 按课程代码 upsert」设计：
 * 代码已存在则更新名称/教师/学分，不存在则新增。整批在一个事务里，任一条非法则整批回滚。</p>
 */
@Data
public class CourseDTO {

    @NotEmpty(message = "课程列表不能为空")
    @Valid
    private List<Item> courses;

    @Data
    public static class Item {

        /** 课程代码，全局唯一，作为 upsert 的匹配键 */
        @NotBlank(message = "课程代码不能为空")
        @Size(max = 30, message = "课程代码过长")
        private String code;

        @NotBlank(message = "课程名称不能为空")
        @Size(max = 100, message = "课程名称过长")
        private String name;

        /** 授课教师，关联 t_user.id，可为空（外教/待定） */
        private Long teacherId;

        /** 学分，0～99.9 */
        @DecimalMin(value = "0", message = "学分不能为负")
        @DecimalMax(value = "99.9", message = "学分过大")
        private BigDecimal credit;
    }
}
