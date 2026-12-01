package com.qst.campusnav.dto;

import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import lombok.Data;

import java.math.BigDecimal;

/**
 * POI 维护 DTO。id 为空表示新增，非空表示修改。
 */
@Data
public class PoiDTO {

    private Long id;

    @NotBlank(message = "POI 名称不能为空")
    @Size(max = 100, message = "名称过长")
    private String name;

    @NotBlank(message = "POI 分类不能为空")
    @Size(max = 30, message = "分类过长")
    private String category;

    @NotNull(message = "所属楼层不能为空")
    private Long floorId;

    @NotNull(message = "X 坐标不能为空")
    private BigDecimal x;

    /** 高度（场景 Y 轴），不传按 0 处理 */
    private BigDecimal y;

    /** 北向坐标（场景 Z 轴），不传按 0 处理 */
    private BigDecimal z;

    /** 仅修改时有效：true 表示把该 POI 重新启用 */
    private Boolean enabled;

    @Size(max = 255, message = "描述过长")
    private String description;
}
