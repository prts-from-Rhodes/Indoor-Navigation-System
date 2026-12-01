package com.qst.campusnav.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableField;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDateTime;

/**
 * 楼层（t_floor）。楼与层合并建模，组合唯一 (building_name, floor_num)。
 * <p>字段命名对齐《需求分析与系统设计》3.2.2：building_name、floor_num、map_file。</p>
 */
@Data
@TableName("t_floor")
public class Floor {

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 楼栋名称，如「双理楼」 */
    @TableField("building_name")
    private String buildingName;

    /** 楼层号，如 4、5 */
    @TableField("floor_num")
    private Integer floorNum;

    /** 楼层显示名，如「四楼」 */
    private String floorName;

    /** 该楼层 3D 模型／遥感图资源路径（Addressables 地址） */
    private String mapFile;

    /** 地图宽度（米） */
    private BigDecimal mapWidth;

    /** 地图高度（米） */
    private BigDecimal mapHeight;

    private LocalDateTime createdAt;
}
