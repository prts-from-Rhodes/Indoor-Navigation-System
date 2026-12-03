package com.qst.campusnav.dto;

import jakarta.validation.constraints.DecimalMin;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import lombok.Data;

import java.math.BigDecimal;

/**
 * 楼层维护 DTO。id 为空表示新增楼层，非空表示修改。
 * <p>对齐设计文档 uc-4 第 1 步「楼层 / 地图资源维护」：管理员录一条楼层，
 * 客户端才能在楼层选择列表里看到它，并按 mapFile 去 Addressables 拉模型。</p>
 */
@Data
public class FloorDTO {

    /** 为空表示新增 */
    private Long id;

    @NotBlank(message = "楼栋名称不能为空")
    @Size(max = 50, message = "楼栋名称过长")
    private String buildingName;

    @NotNull(message = "楼层号不能为空")
    @Min(value = -5, message = "楼层号不能小于 -5")
    @Max(value = 99, message = "楼层号不能大于 99")
    private Integer floorNum;

    @NotBlank(message = "楼层显示名不能为空")
    @Size(max = 50, message = "楼层显示名过长")
    private String floorName;

    /** 该楼层 3D 模型／遥感图资源路径（Addressables 地址），可为空：先建档后补模型 */
    @Size(max = 255, message = "地图资源路径过长")
    private String mapFile;

    /** 地图宽度（米），不传按 0 处理 */
    @DecimalMin(value = "0", message = "地图宽度不能为负")
    private BigDecimal mapWidth;

    /** 地图高度（米），不传按 0 处理 */
    @DecimalMin(value = "0", message = "地图高度不能为负")
    private BigDecimal mapHeight;
}
