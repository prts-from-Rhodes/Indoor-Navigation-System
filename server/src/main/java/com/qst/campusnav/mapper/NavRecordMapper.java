package com.qst.campusnav.mapper;

import com.qst.campusnav.entity.NavRecord;
import com.qst.campusnav.vo.NavHistoryRow;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;

import java.math.BigDecimal;
import java.time.LocalDateTime;
import java.util.List;

/**
 * 导航记录数据访问。
 *
 * <p>SQL 全部写在 {@code resources/mapper/NavRecordMapper.xml}。这里下沉了三类带业务语义的语句：</p>
 * <ul>
 *   <li>联表查询：历史列表需要起终点名称，一次 JOIN 取回，避免逐条回查 POI（N+1）；</li>
 *   <li>条件更新：状态迁移必须由 {@code WHERE status = 1} 裁决，影响行数为 0 即说明已被并发请求抢先迁移；</li>
 *   <li>计数：判断用户是否已有进行中的导航，以及历史分页的总数。</li>
 * </ul>
 *
 * <p>分页不再依赖分页插件：由调用方算好 offset/size，SQL 里显式写 LIMIT，
 * 总数单独用 {@link #countHistory(Long)} 取，两条语句条件保持一致。</p>
 */
@Mapper
public interface NavRecordMapper {

    /**
     * 分页查询某用户的历史记录，并联表带出起点与终点名称。
     * <p>旧实现在 Service 里对每条记录调用两次 {@code selectById} 取名字，10 条记录即 20 次额外查询；
     * 改为一次 JOIN 后，整页固定 2 次 SQL（count + 数据）。</p>
     *
     * @param offset 偏移量，从 0 开始
     * @param size   每页条数
     */
    List<NavHistoryRow> selectHistoryPage(@Param("userId") Long userId,
                                          @Param("offset") long offset,
                                          @Param("size") long size);

    /** 该用户的历史记录总数，与分页语句条件一致。 */
    long countHistory(@Param("userId") Long userId);

    /**
     * 单条详情，同样联表带出名称。
     */
    NavHistoryRow selectHistoryById(@Param("id") Long id);

    /**
     * 该用户进行中的记录数。仅用于给出友好提示，真正的并发保护是唯一索引 uk_nav_ongoing_user。
     */
    long countOngoing(@Param("userId") Long userId);

    /** 按主键取导航记录（判断状态、计算起点用）。 */
    NavRecord selectById(@Param("id") Long id);

    /** 新增导航记录，回填自增主键（keyProperty）。 */
    int insert(NavRecord record);

    /**
     * 正常完成：仅当记录仍处于进行中时迁移到已完成，并一次性写入里程与轨迹。
     *
     * @return 影响行数；0 表示该记录已被其他请求结束（或状态不符），调用方应返回 409
     */
    int finishIfOngoing(@Param("id") Long id,
                        @Param("endTime") LocalDateTime endTime,
                        @Param("mileage") BigDecimal mileage,
                        @Param("track") String track);

    /**
     * 中断：仅当记录仍处于进行中时迁移到已中断，并清空里程与轨迹。
     *
     * @return 影响行数；0 表示已被并发请求处理
     */
    int abortIfOngoing(@Param("id") Long id, @Param("endTime") LocalDateTime endTime);
}
