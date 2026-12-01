package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.qst.campusnav.entity.Schedule;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;

import java.util.Collection;
import java.util.List;

/**
 * 排课数据访问。
 * <p>教室状态判定需要两个集合：这些教室「今天的」排课、以及这些教室「是否曾排过课」。
 * 后者用于区分「今天没课（空闲）」与「从未排课（未知）」，是设计文档 C3 的口径。</p>
 */
@Mapper
public interface ScheduleMapper extends BaseMapper<Schedule> {

    /** 指定星期、指定教室集合的排课，按开始时间升序。 */
    @Select("""
            <script>
            SELECT * FROM t_schedule
             WHERE week_day = #{weekDay}
               AND poi_id IN
               <foreach collection='poiIds' item='id' open='(' separator=',' close=')'>#{id}</foreach>
             ORDER BY start_time ASC
            </script>
            """)
    List<Schedule> selectByPoiIdsAndWeekDay(@Param("poiIds") Collection<Long> poiIds,
                                            @Param("weekDay") int weekDay);

    /**
     * 这些教室中，哪些在整张课表里至少出现过一次排课。
     * <p>返回的 poiId 集合即「有课表记录」的教室；不在集合中的教室判为 unknown。</p>
     */
    @Select("""
            <script>
            SELECT DISTINCT poi_id FROM t_schedule
             WHERE poi_id IN
             <foreach collection='poiIds' item='id' open='(' separator=',' close=')'>#{id}</foreach>
            </script>
            """)
    List<Long> selectScheduledPoiIds(@Param("poiIds") Collection<Long> poiIds);
}
