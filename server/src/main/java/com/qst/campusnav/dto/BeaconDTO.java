package com.qst.campusnav.dto;

import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDate;

/**
 * 信标台账维护 DTO（UC-4 管理地图 · 信标台账维护）。
 * <p>id 为空表示新增，非空表示修改。坐标口径与 {@link PoiDTO} 一致：
 * x 东向、y 高度、z 北向；入库时转换为 x_pos / z_pos / y_pos。</p>
 */
@Data
public class BeaconDTO {

    private Long id;

    @NotBlank(message = "信标编号不能为空")
    @Size(max = 20, message = "信标编号过长")
    private String code;

    @NotBlank(message = "MAC 地址不能为空")
    @Pattern(regexp = "^([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}$",
            message = "MAC 地址格式应为 AA:BB:CC:DD:EE:FF")
    private String mac;

    @NotNull(message = "所属楼层不能为空")
    private Long floorId;

    @NotNull(message = "X 坐标不能为空")
    private BigDecimal x;

    /** 高度（场景 Y 轴），不传按 0 处理 */
    private BigDecimal y;

    /** 北向坐标（场景 Z 轴），不传按 0 处理 */
    private BigDecimal z;

    /** 1 在网 / 0 停用，不传视为在网 */
    private Integer status;

    /** 安装日期，可不传 */
    private LocalDate installDate;
}
