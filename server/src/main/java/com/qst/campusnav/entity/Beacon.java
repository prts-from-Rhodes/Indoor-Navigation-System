package com.qst.campusnav.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDate;

/**
 * 蓝牙信标（t_beacon）。code、mac 各自唯一；status：0 停用 / 1 启用。
 */
@Data
@TableName("t_beacon")
public class Beacon {

    @TableId(type = IdType.AUTO)
    private Long id;

    /** 信标编号，如 SL-4-01 */
    private String code;

    /** MAC 地址，格式 AA:BB:CC:DD:EE:FF */
    private String mac;

    private Long floorId;

    private BigDecimal x;

    private BigDecimal y;

    private BigDecimal z;

    private Integer status;

    private LocalDate installDate;
}
