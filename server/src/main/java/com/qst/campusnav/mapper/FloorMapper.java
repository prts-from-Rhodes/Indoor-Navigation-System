package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.qst.campusnav.entity.Floor;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;

import java.util.List;

/**
 * 楼层数据访问。
 */
@Mapper
public interface FloorMapper extends BaseMapper<Floor> {

    /**
     * 按楼宇名称查楼层；building 为空时返回全部。
     * <p>排序按「楼宇 → 楼层号」，保证客户端楼层选择列表的顺序稳定。</p>
     */
    @Select("""
            <script>
            SELECT * FROM t_floor
            <where>
              <if test='building != null and !building.isEmpty()'>AND building_name = #{building}</if>
            </where>
            ORDER BY building_name ASC, floor_num ASC
            </script>
            """)
    List<Floor> selectByBuilding(@Param("building") String building);

    /**
     * 同楼同层号是否已存在（BR-F1，对应 uk_building_floor）。
     *
     * @param excludeId 修改时排除自身；新增传 null
     */
    @Select("""
            <script>
            SELECT COUNT(1) FROM t_floor
             WHERE building_name = #{building}
               AND floor_num = #{floorNum}
            <if test='excludeId != null'>AND id &lt;&gt; #{excludeId}</if>
            </script>
            """)
    long countByBuildingAndFloor(@Param("building") String building,
                                 @Param("floorNum") Integer floorNum,
                                 @Param("excludeId") Long excludeId);
}
