package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.qst.campusnav.entity.Beacon;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;

import java.util.Collection;
import java.util.List;

/**
 * 信标数据访问。
 */
@Mapper
public interface BeaconMapper extends BaseMapper<Beacon> {

    /**
     * 按 MAC 批量取已启用信标（定位解算的第一步：把客户端上报的 MAC 匹配到信标台账）。
     * <p>MAC 已在 Service 侧统一转大写去重，这里只负责按集合查询。</p>
     */
    @Select("""
            <script>
            SELECT * FROM t_beacon
             WHERE status = 1
               AND mac_address IN
               <foreach collection='macs' item='m' open='(' separator=',' close=')'>#{m}</foreach>
            </script>
            """)
    List<Beacon> selectEnabledByMacs(@Param("macs") Collection<String> macs);

    /** 某楼层已启用的信标，供点位核对与后续指纹库建设使用。 */
    @Select("SELECT * FROM t_beacon WHERE floor_id = #{floorId} AND status = 1 ORDER BY id ASC")
    List<Beacon> selectEnabledByFloor(@Param("floorId") Long floorId);
}
