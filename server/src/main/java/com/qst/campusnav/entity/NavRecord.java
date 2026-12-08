package com.qst.campusnav.entity;

import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDateTime;

/**
 * 导航记录（t_nav_record）。status：1 进行中 / 2 已完成 / 3 已中断。
 * <p>字段命名对齐《需求分析与系统设计》3.2.3：track_points、total_distance。
 * 轨迹与里程只在正常完成时一次性写入，进行中与中断均为空。</p>
 */
@Data
public class NavRecord {

    private Long id;

    private Long userId;

    private Long startPoiId;

    private Long endPoiId;

    private BigDecimal startX;

    private BigDecimal startZ;

    private LocalDateTime startTime;

    private LocalDateTime endTime;

    private Integer status;

    /** 总里程（米），与轨迹同批写入 */
    private BigDecimal totalDistance;

    /** 轨迹点 JSON，终态一次性写入 */
    private String trackPoints;
}
