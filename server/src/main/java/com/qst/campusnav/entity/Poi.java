package com.qst.campusnav.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;

/**
 * POI 兴趣点（t_poi）。坐标单位为米，局部直角坐标系。
 */
@Data
@TableName("t_poi")
public class Poi {

    @TableId(type = IdType.AUTO)
    private Long id;

    private String name;

    /** 分类：classroom / office / toilet / stairs / exit / canteen 等 */
    private String category;

    private Long floorId;

    private BigDecimal x;

    private BigDecimal y;

    private BigDecimal z;

    private String description;
}
