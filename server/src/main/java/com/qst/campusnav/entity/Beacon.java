package com.qst.campusnav.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableField;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDate;

/**
 * 蓝牙信标（t_beacon）。
 * <p>字段命名对齐《需求分析与系统设计》3.2.3：mac_address、x_pos、y_pos；
 * 实际表额外保留 z_pos 承载高度。</p>
 */
@Data
@TableName("t_beacon")
public class Beacon {

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 信标编号，如 SL-4-01 */
    private String code;

    /** MAC 地址，格式 AA:BB:CC:DD:EE:FF（定位匹配依据） */
    @TableField("mac_address")
    private String macAddress;

    private Long floorId;

    /** 东向坐标（米） */
    @TableField("x_pos")
    private BigDecimal xPos;

    /** 北向坐标（米） */
    @TableField("y_pos")
    private BigDecimal yPos;

    /** 高度坐标（米） */
    @TableField("z_pos")
    private BigDecimal zPos;

    /** 0 停用 / 1 启用 */
    private Integer status;

    private LocalDate installDate;
}
