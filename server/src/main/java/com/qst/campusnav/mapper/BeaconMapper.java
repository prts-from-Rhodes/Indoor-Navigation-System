package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.qst.campusnav.entity.Beacon;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;
import org.apache.ibatis.annotations.Update;

import java.util.Collection;
import java.util.List;

/**
 * 信标数据访问。
 * <p>信标不设物理删除（设计文档 B4 同口径）：停用即 {@code status = 0}，
 * 停用后退出定位解算，但现场台账仍可追溯。</p>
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

    /**
     * 台账条件查询：楼层、是否包含停用项。
     * <p>默认只返回在网信标（status = 1）；管理员传 includeDisabled = true 才可见停用项。</p>
     */
    @Select("""
            <script>
            SELECT * FROM t_beacon
            <where>
              <if test='floorId != null'>AND floor_id = #{floorId}</if>
              <if test='includeDisabled == null or !includeDisabled'>AND status = 1</if>
            </where>
            ORDER BY floor_id ASC, code ASC
            </script>
            """)
    List<Beacon> selectByCondition(@Param("floorId") Long floorId,
                                   @Param("includeDisabled") Boolean includeDisabled);

    /**
     * 统计占用同一 MAC 的信标数（BR-B1：MAC 全局唯一，是定位观测匹配台账的唯一依据）。
     *
     * @param excludeId 修改场景传自身 id，避免把自己算成重复
     */
    @Select("""
            <script>
            SELECT COUNT(1) FROM t_beacon
             WHERE mac_address = #{mac}
            <if test='excludeId != null'>AND id != #{excludeId}</if>
            </script>
            """)
    long countByMac(@Param("mac") String mac, @Param("excludeId") Long excludeId);

    /**
     * 统计占用同一编号的信标数。
     * <p>建表约束 {@code uk_beacon_code} 是<b>全局唯一</b>（不是楼层内唯一），
     * 因此这里按全局校验，与数据库约束保持一致，避免多楼层同名绕过校验后撞唯一索引。</p>
     */
    @Select("""
            <script>
            SELECT COUNT(1) FROM t_beacon
             WHERE code = #{code}
            <if test='excludeId != null'>AND id != #{excludeId}</if>
            </script>
            """)
    long countByCode(@Param("code") String code, @Param("excludeId") Long excludeId);

    /**
     * 停用信标：仅当当前仍在网时置 0，避免重复停用互相覆盖。
     *
     * @return 影响行数；0 表示不存在或已停用
     */
    @Update("UPDATE t_beacon SET status = 0 WHERE id = #{id} AND status = 1")
    int disableById(@Param("id") Long id);
}
