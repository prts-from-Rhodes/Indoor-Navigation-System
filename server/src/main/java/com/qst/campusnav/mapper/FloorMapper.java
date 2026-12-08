package com.qst.campusnav.mapper;

import com.qst.campusnav.entity.Floor;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;

import java.util.Collection;
import java.util.List;

/**
 * 楼层数据访问。
 *
 * <p>SQL 全部写在 {@code resources/mapper/FloorMapper.xml}，接口只留方法签名。</p>
 */
@Mapper
public interface FloorMapper {

    /**
     * 按楼宇名称查楼层；building 为空时返回全部。
     * <p>排序按「楼宇 → 楼层号」，保证客户端楼层选择列表的顺序稳定。</p>
     */
    List<Floor> selectByBuilding(@Param("building") String building);

    /**
     * 同楼同层号是否已存在（BR-F1，对应 uk_building_floor）。
     *
     * @param excludeId 修改时排除自身；新增传 null
     */
    long countByBuildingAndFloor(@Param("building") String building,
                                 @Param("floorNum") Integer floorNum,
                                 @Param("excludeId") Long excludeId);

    /** 按主键取楼层。 */
    Floor selectById(@Param("id") Long id);

    /** 按主键集合批量取楼层，POI / 课表装配时一次取回楼栋名。 */
    List<Floor> selectByIds(@Param("ids") Collection<Long> ids);

    /** 新增楼层，回填自增主键。 */
    int insert(Floor floor);

    /** 按主键更新非空字段。 */
    int updateById(Floor floor);
}
