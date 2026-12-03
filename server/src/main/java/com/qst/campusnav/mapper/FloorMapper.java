package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.qst.campusnav.entity.Floor;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;

import java.util.List;

/**
 * 楼层数据访问。
 *
 * <p>SQL 写在 {@code resources/mapper/FloorMapper.xml}，接口只留方法签名。</p>
 */
@Mapper
public interface FloorMapper extends BaseMapper<Floor> {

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
}
