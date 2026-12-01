package com.qst.campusnav.entity;

import com.baomidou.mybatisplus.annotation.IdType;
import com.baomidou.mybatisplus.annotation.TableField;
import com.baomidou.mybatisplus.annotation.TableId;
import com.baomidou.mybatisplus.annotation.TableName;
import lombok.Data;

import java.math.BigDecimal;
import java.time.LocalDateTime;

/**
 * POI 兴趣点（t_poi）。坐标单位为米，局部直角坐标系。
 * <p>字段命名对齐《需求分析与系统设计》3.2.3：poi_name、poi_type、x_pos、y_pos、
 * uploader_id、audit_status。系统不设众包提交与审核流程，管理员录入即为
 * audit_status=3（生效），对客户端可见；停用改为 0，不做物理删除。</p>
 */
@Data
@TableName("t_poi")
public class Poi {

    /** 生效状态：管理员录入即生效，客户端可检索 */
    public static final int AUDIT_EFFECTIVE = 3;
    /** 生效状态：已停用，客户端不可见 */
    public static final int AUDIT_DISABLED = 0;

    @TableId(type = IdType.AUTO)
    private Long id;

    /** POI 名称 */
    @TableField("poi_name")
    private String poiName;

    /** POI 类型：classroom / office / toilet / stairs / exit / canteen 等 */
    @TableField("poi_type")
    private String poiType;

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

    /** 录入的管理员，关联 t_user.id */
    private Long uploaderId;

    /** 3 生效 / 0 停用 */
    private Integer auditStatus;

    private String description;

    private LocalDateTime createdAt;
}
