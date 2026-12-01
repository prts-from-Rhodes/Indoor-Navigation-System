package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.baomidou.mybatisplus.extension.plugins.pagination.Page;
import com.qst.campusnav.entity.NavRecord;
import com.qst.campusnav.vo.NavHistoryRow;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;
import org.apache.ibatis.annotations.Update;

import java.math.BigDecimal;
import java.time.LocalDateTime;

/**
 * 导航记录数据访问。
 * <p>除通用 CRUD 外，这里下沉了三类带业务语义的语句：</p>
 * <ul>
 *   <li>联表查询：历史列表需要起终点名称，一次 JOIN 取回，避免逐条回查 POI（N+1）；</li>
 *   <li>条件更新：状态迁移必须由 {@code WHERE status = 1} 裁决，影响行数为 0 即说明已被并发请求抢先迁移；</li>
 *   <li>计数：判断用户是否已有进行中的导航。</li>
 * </ul>
 */
@Mapper
public interface NavRecordMapper extends BaseMapper<NavRecord> {

    /**
     * 分页查询某用户的历史记录，并联表带出起点与终点名称。
     * <p>旧实现在 Service 里对每条记录调用两次 {@code selectById} 取名字，10 条记录即 20 次额外查询；
     * 改为一次 JOIN 后，整页固定 2 次 SQL（count + 数据）。</p>
     */
    @Select("""
            SELECT r.id,
                   r.user_id        AS userId,
                   r.start_poi_id   AS startPoiId,
                   sp.poi_name      AS startPoiName,
                   r.end_poi_id     AS endPoiId,
                   ep.poi_name      AS endPoiName,
                   r.start_time     AS startTime,
                   r.end_time       AS endTime,
                   r.status         AS status,
                   r.total_distance AS totalDistance,
                   r.track_points   AS trackPoints
              FROM t_nav_record r
              LEFT JOIN t_poi sp ON sp.id = r.start_poi_id
              LEFT JOIN t_poi ep ON ep.id = r.end_poi_id
             WHERE r.user_id = #{userId}
             ORDER BY r.start_time DESC, r.id DESC
            """)
    Page<NavHistoryRow> selectHistoryPage(Page<NavHistoryRow> page, @Param("userId") Long userId);

    /**
     * 单条详情，同样联表带出名称。
     */
    @Select("""
            SELECT r.id,
                   r.user_id        AS userId,
                   r.start_poi_id   AS startPoiId,
                   sp.poi_name      AS startPoiName,
                   r.end_poi_id     AS endPoiId,
                   ep.poi_name      AS endPoiName,
                   r.start_time     AS startTime,
                   r.end_time       AS endTime,
                   r.status         AS status,
                   r.total_distance AS totalDistance,
                   r.track_points   AS trackPoints
              FROM t_nav_record r
              LEFT JOIN t_poi sp ON sp.id = r.start_poi_id
              LEFT JOIN t_poi ep ON ep.id = r.end_poi_id
             WHERE r.id = #{id}
            """)
    NavHistoryRow selectHistoryById(@Param("id") Long id);

    /**
     * 该用户进行中的记录数。仅用于给出友好提示，真正的并发保护是唯一索引 uk_nav_ongoing_user。
     */
    @Select("SELECT COUNT(1) FROM t_nav_record WHERE user_id = #{userId} AND status = 1")
    long countOngoing(@Param("userId") Long userId);

    /**
     * 正常完成：仅当记录仍处于进行中时迁移到已完成，并一次性写入里程与轨迹。
     *
     * @return 影响行数；0 表示该记录已被其他请求结束（或状态不符），调用方应返回 409
     */
    @Update("""
            UPDATE t_nav_record
               SET status = 2,
                   end_time = #{endTime},
                   total_distance = #{mileage},
                   track_points = #{track}
             WHERE id = #{id}
               AND status = 1
            """)
    int finishIfOngoing(@Param("id") Long id,
                        @Param("endTime") LocalDateTime endTime,
                        @Param("mileage") BigDecimal mileage,
                        @Param("track") String track);

    /**
     * 中断：仅当记录仍处于进行中时迁移到已中断，并清空里程与轨迹。
     *
     * @return 影响行数；0 表示已被并发请求处理
     */
    @Update("""
            UPDATE t_nav_record
               SET status = 3,
                   end_time = #{endTime},
                   total_distance = NULL,
                   track_points = NULL
             WHERE id = #{id}
               AND status = 1
            """)
    int abortIfOngoing(@Param("id") Long id, @Param("endTime") LocalDateTime endTime);
}
