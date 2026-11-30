package com.qst.campusnav.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDateTime;

/**
 * 导航记录（t_nav_record）。status：1 进行中 / 2 已完成 / 3 已取消。
 */
@Data
@TableName("t_nav_record")
public class NavRecord {

    @TableId(type = IdType.AUTO)
    private Long id;

    private Long userId;

    private Long startPoiId;

    private Long endPoiId;

    private BigDecimal startX;

    private BigDecimal startZ;

    private LocalDateTime startTime;

    private LocalDateTime endTime;

    private Integer status;

    /** 里程（米），仅正常完成时写入 */
    private BigDecimal mileage;

    /** 轨迹点 JSON，仅正常完成时写入 */
    private String track;
}
