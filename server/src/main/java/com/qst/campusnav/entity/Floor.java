package com.qst.campusnav.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDateTime;

/**
 * 楼层（t_floor）。组合唯一 (building, floor_no)。
 */
@Data
@TableName("t_floor")
public class Floor {

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 建筑名称，如「双理楼」 */
    private String building;

    /** 楼层号，如 4、5 */
    private Integer floorNo;

    /** 楼层显示名，如「四楼」 */
    private String floorName;

    /** 地图宽度（米） */
    private BigDecimal mapWidth;

    /** 地图高度（米） */
    private BigDecimal mapHeight;

    private LocalDateTime createdAt;
}
