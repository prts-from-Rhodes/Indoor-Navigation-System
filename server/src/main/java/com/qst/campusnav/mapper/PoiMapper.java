package com.qst.campusnav.mapper;

import com.qst.campusnav.entity.Poi;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;

import java.util.Collection;
import java.util.List;

/**
 * 兴趣点数据访问。
 *
 * <p>SQL 全部写在 {@code resources/mapper/PoiMapper.xml}，接口只留方法签名。</p>
 *
 * <p>POI 不设物理删除（设计文档 B4），停用以 {@code audit_status = 0} 表达，因此这里提供
 * 一个带状态条件的停用语句，影响行数为 0 即说明该 POI 已停用或不存在。</p>
 */
@Mapper
public interface PoiMapper {

    /**
     * 条件查询：楼层、类型、是否包含已停用。
     * <p>默认只返回生效项（audit_status = 3）；管理员传 includeDisabled = true 才可见停用项。</p>
     */
    List<Poi> selectByCondition(@Param("floorId") Long floorId,
                                @Param("poiType") String poiType,
                                @Param("includeDisabled") Boolean includeDisabled);

    /**
     * 查某楼层下生效的指定类型 POI，用于教室状态判定（poi_type = classroom）。
     */
    List<Poi> selectEffectiveByFloorAndType(@Param("floorId") Long floorId,
                                            @Param("poiType") String poiType);

    /**
     * 停用 POI：仅当当前仍生效时置 0，避免重复停用覆盖审计信息。
     *
     * @return 影响行数；0 表示不存在或已停用
     */
    int disableById(@Param("id") Long id);

    /** 按主键取 POI（含已停用项，历史导航仍需展示名称）。 */
    Poi selectById(@Param("id") Long id);

    /** 按主键集合批量取 POI，课表与教室状态装配时一次取回。 */
    List<Poi> selectByIds(@Param("ids") Collection<Long> ids);

    /**
     * 同楼层内生效 POI 的重名计数（新增/修改前校验）。
     *
     * @param excludeId 修改时排除自身；新增传 null
     */
    long countByNameInFloor(@Param("floorId") Long floorId,
                            @Param("poiName") String poiName,
                            @Param("excludeId") Long excludeId);

    /** 新增 POI，回填自增主键。 */
    int insert(Poi poi);

    /** 按主键更新非空字段。 */
    int updateById(Poi poi);
}
