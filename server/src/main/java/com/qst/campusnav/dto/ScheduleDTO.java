package com.qst.campusnav.dto;

import com.fasterxml.jackson.annotation.JsonFormat;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.NotNull;
import lombok.Data;

import java.time.LocalTime;

/**
 * 排课维护 DTO（UC-4 管理地图 · 教室状态维护）。
 * <p>教室「上课 / 空闲」不是一张状态表，而是由排课记录实时推出来的：
 * {@code ScheduleService.classroomStatus()} 按当前星期与时刻去匹配 {@code t_schedule}。
 * 因此维护教室状态的唯一入口就是维护排课记录。</p>
 *
 * <p>时间字段同时接受 {@code 08:00} 与 {@code 08:00:00}，输出统一为 {@code HH:mm:ss}。</p>
 */
@Data
public class ScheduleDTO {

    /** 为空表示新增 */
    private Long id;

    @NotNull(message = "课表所属用户不能为空")
    private Long userId;

    @NotNull(message = "课程不能为空")
    private Long courseId;

    /** 上课教室，必须是 t_poi 中已生效的 classroom 类型 POI */
    @NotNull(message = "上课教室不能为空")
    private Long poiId;

    /** 星期：1 周一 … 7 周日 */
    @NotNull(message = "星期不能为空")
    @Min(value = 1, message = "星期取值 1～7")
    @Max(value = 7, message = "星期取值 1～7")
    private Integer weekDay;

    @NotNull(message = "开始时间不能为空")
    @JsonFormat(pattern = "HH:mm[:ss]")
    private LocalTime startTime;

    @NotNull(message = "结束时间不能为空")
    @JsonFormat(pattern = "HH:mm[:ss]")
    private LocalTime endTime;

    /** 起始教学周，不传默认 1 */
    @Min(value = 1, message = "起始教学周不能小于 1")
    private Integer weekStart;

    /** 结束教学周，不传默认 18 */
    @Min(value = 1, message = "结束教学周不能小于 1")
    private Integer weekEnd;
}
