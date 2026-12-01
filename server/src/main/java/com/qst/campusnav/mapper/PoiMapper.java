package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.qst.campusnav.entity.Poi;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;
import org.apache.ibatis.annotations.Update;

import java.util.List;

/**
 * 兴趣点数据访问。
 * <p>POI 不设物理删除（设计文档 B4），停用以 {@code audit_status = 0} 表达，因此这里提供
 * 一个带状态条件的停用语句，影响行数为 0 即说明该 POI 已停用或不存在。</p>
 */
@Mapper
public interface PoiMapper extends BaseMapper<Poi> {

    /**
     * 条件查询：楼层、类型、是否包含已停用。
     * <p>默认只返回生效项（audit_status = 3）；管理员传 includeDisabled = true 才可见停用项。</p>
     */
    @Select("""
            <script>
            SELECT * FROM t_poi
            <where>
              <if test='floorId != null'>AND floor_id = #{floorId}</if>
              <if test='poiType != null and !poiType.isEmpty()'>AND poi_type = #{poiType}</if>
              <if test='includeDisabled == null or !includeDisabled'>AND audit_status = 3</if>
            </where>
            ORDER BY floor_id ASC, id ASC
            </script>
            """)
    List<Poi> selectByCondition(@Param("floorId") Long floorId,
                                @Param("poiType") String poiType,
                                @Param("includeDisabled") Boolean includeDisabled);

    /**
     * 查某楼层下生效的指定类型 POI，用于教室状态判定（poi_type = classroom）。
     */
    @Select("""
            SELECT * FROM t_poi
             WHERE floor_id = #{floorId}
               AND poi_type = #{poiType}
               AND audit_status = 3
             ORDER BY id ASC
            """)
    List<Poi> selectEffectiveByFloorAndType(@Param("floorId") Long floorId,
                                            @Param("poiType") String poiType);

    /**
     * 停用 POI：仅当当前仍生效时置 0，避免重复停用覆盖审计信息。
     *
     * @return 影响行数；0 表示不存在或已停用
     */
    @Update("UPDATE t_poi SET audit_status = 0 WHERE id = #{id} AND audit_status = 3")
    int disableById(@Param("id") Long id);
}
