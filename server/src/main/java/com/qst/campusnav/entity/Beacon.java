package com.qst.campusnav.entity;

import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDate;

/**
 * 蓝牙信标（t_beacon）。
 * <p>字段命名对齐《需求分析与系统设计》3.2.3：mac_address、x_pos、y_pos；
 * 实际表额外保留 z_pos 承载高度。</p>
 */
@Data
public class Beacon {

    private Long id;

    /** 信标编号，如 SL-4-01 */
    private String code;

    /** MAC 地址，格式 AA:BB:CC:DD:EE:FF（定位匹配依据） */
    private String macAddress;

    private Long floorId;

    /** 东向坐标（米） */
    private BigDecimal xPos;

    /** 北向坐标（米） */
    private BigDecimal yPos;

    /** 高度坐标（米） */
    private BigDecimal zPos;

    /** 0 停用 / 1 启用 */
    private Integer status;

    private LocalDate installDate;
}
