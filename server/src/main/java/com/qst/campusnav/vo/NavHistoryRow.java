package com.qst.campusnav.vo;

import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDateTime;

/**
 * 导航记录联表查询的中间结果（导航记录 + 起终点名称）。
 * <p>只用于 Mapper 接收结果，不直接对外返回；对外仍由 {@link ApiVO.NavHistoryVO} 承载，
 * 以便控制字段与轨迹点的呈现方式。</p>
 */
@Data
public class NavHistoryRow {

    private Long id;

    /** 归属用户，用于详情接口的越权校验 */
    private Long userId;

    private Long startPoiId;
    private String startPoiName;

    private Long endPoiId;
    private String endPoiName;

    private LocalDateTime startTime;
    private LocalDateTime endTime;

    /** 1 进行中 / 2 已完成 / 3 已中断 */
    private Integer status;

    private BigDecimal totalDistance;

    /** 轨迹 JSON 原文，仅在需要时解析为点数 */
    private String trackPoints;
}
