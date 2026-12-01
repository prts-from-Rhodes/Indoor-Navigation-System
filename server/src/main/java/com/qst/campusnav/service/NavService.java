package com.qst.campusnav.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.baomidou.mybatisplus.core.conditions.update.LambdaUpdateWrapper;
import com.baomidou.mybatisplus.extension.plugins.pagination.Page;
import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.NavDTO;
import com.qst.campusnav.entity.NavRecord;
import com.qst.campusnav.entity.Poi;
import com.qst.campusnav.mapper.NavRecordMapper;
import com.qst.campusnav.mapper.PoiMapper;
import com.qst.campusnav.mapper.UserMapper;
import com.qst.campusnav.security.UserContext;
import com.qst.campusnav.vo.ApiVO;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.util.StringUtils;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;

/**
 * 导航生命周期服务。
 * <p>状态机：1 进行中 → 2 已完成（正常结束，写轨迹与里程）/ 3 已取消（中断，不写轨迹）。
 * 只有 status=1 的记录可以被结束或中断，重复请求返回 409。</p>
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class NavService {

    /** 状态常量 */
    public static final int STATUS_ONGOING = 1;
    public static final int STATUS_FINISHED = 2;
    public static final int STATUS_ABORTED = 3;

    private final NavRecordMapper navRecordMapper;
    private final PoiMapper poiMapper;
    private final UserMapper userMapper;
    private final LocateService locateService;
    private final ObjectMapper objectMapper;

    /**
     * 最近一次定位结果缓存（navId → 位置）。
     * <p>实时坐标属于高频数据，按设计不落库，只做进程内短时缓存。</p>
     */
    private final Map<Long, ApiVO.LocationVO> lastLocationCache = new ConcurrentHashMap<>();

    /**
     * 发起导航：校验终点存在 → 创建进行中记录。
     */
    @Transactional
    public ApiVO.NavStartVO start(NavDTO.StartReq req) {
        Long userId = UserContext.userId();

        Poi endPoi = poiMapper.selectById(req.getEndPoiId());
        if (endPoi == null) {
            throw BusinessException.notFound("终点 POI 不存在：" + req.getEndPoiId());
        }
        // UC-2 A1：目的地不存在或未生效都拒绝作为导航目标
        if (!Integer.valueOf(Poi.AUDIT_EFFECTIVE).equals(endPoi.getAuditStatus())) {
            throw BusinessException.badRequest("终点 POI 已停用，不能作为导航目标：" + endPoi.getPoiName());
        }

        Poi startPoi = null;
        if (req.getStartPoiId() != null) {
            startPoi = poiMapper.selectById(req.getStartPoiId());
            if (startPoi == null) {
                throw BusinessException.notFound("起点 POI 不存在：" + req.getStartPoiId());
            }
            if (!Integer.valueOf(Poi.AUDIT_EFFECTIVE).equals(startPoi.getAuditStatus())) {
                throw BusinessException.badRequest("起点 POI 已停用：" + startPoi.getPoiName());
            }
        }

        // 同一用户不允许同时存在两条进行中的导航。
        // 这里的 count 只用于给出友好提示；真正的并发保护在下面的唯一索引
        // uk_nav_ongoing_user（生成列 ongoing_user）——快照读拦不住并发，唯一索引能。
        Long ongoing = navRecordMapper.selectCount(new LambdaQueryWrapper<NavRecord>()
                .eq(NavRecord::getUserId, userId)
                .eq(NavRecord::getStatus, STATUS_ONGOING));
        if (ongoing != null && ongoing > 0) {
            throw BusinessException.conflict("已有进行中的导航，请先完成或中断");
        }

        NavRecord record = new NavRecord();
        record.setUserId(userId);
        record.setStartPoiId(req.getStartPoiId());
        record.setEndPoiId(req.getEndPoiId());
        record.setStartX(req.getStartX() != null ? req.getStartX() : (startPoi != null ? startPoi.getXPos() : null));
        record.setStartZ(req.getStartZ() != null ? req.getStartZ() : (startPoi != null ? startPoi.getYPos() : null));
        record.setStartTime(LocalDateTime.now());
        record.setStatus(STATUS_ONGOING);
        try {
            navRecordMapper.insert(record);
        } catch (DuplicateKeyException e) {
            // 并发下两个请求可能同时通过上面的 count 校验，只有一个能插入成功
            log.warn("并发发起导航被唯一索引拦截 userId={}", userId);
            throw BusinessException.conflict("已有进行中的导航，请先完成或中断");
        }

        return ApiVO.NavStartVO.builder()
                .navId(record.getId())
                .status(record.getStatus())
                .startPoiId(record.getStartPoiId())
                .startPoiName(startPoi == null ? null : startPoi.getPoiName())
                .endPoiId(endPoi.getId())
                .endPoiName(endPoi.getPoiName())
                .endFloorId(endPoi.getFloorId())
                .endPoiX(endPoi.getXPos())
                .endPoiY(endPoi.getZPos())
                .endPoiZ(endPoi.getYPos())
                .startTime(record.getStartTime())
                .build();
    }

    /**
     * 上报信号并解算：解算结果写入缓存，供 /nav/location 拉取。
     */
    public ApiVO.LocationVO reportBeacon(NavDTO.BeaconReportReq req) {
        NavRecord record = requireOwnedOngoing(req.getNavId());
        ApiVO.LocationVO location = locateService.locate(req.getSignals());
        lastLocationCache.put(record.getId(), location);
        return location;
    }

    /**
     * 拉取最近解算坐标。没有解算记录时返回 404。
     */
    public ApiVO.LocationVO location(Long navId) {
        NavRecord record = requireOwnedOngoing(navId);
        ApiVO.LocationVO location = lastLocationCache.get(record.getId());
        if (location == null) {
            throw BusinessException.notFound("暂无定位结果，请先上报信标信号");
        }
        return location;
    }

    /**
     * 正常完成：1 → 2，写轨迹与里程。
     * <p>并发保护：用「带 status=1 条件的更新」做终态迁移，受影响行数为 0 说明已被别的
     * 请求抢先结束，直接 409；不再依赖先读后判断（快照读在并发下会同时通过）。</p>
     */
    @Transactional
    public ApiVO.NavHistoryVO finish(NavDTO.FinishReq req) {
        NavRecord record = requireOwnedOngoing(req.getNavId());

        BigDecimal mileage = req.getMileage();
        if (mileage == null && StringUtils.hasText(req.getTrack())) {
            mileage = calcMileage(req.getTrack());
        }

        LocalDateTime endTime = LocalDateTime.now();
        int rows = navRecordMapper.update(null, new LambdaUpdateWrapper<NavRecord>()
                .eq(NavRecord::getId, req.getNavId())
                .eq(NavRecord::getStatus, STATUS_ONGOING)
                .set(NavRecord::getStatus, STATUS_FINISHED)
                .set(NavRecord::getEndTime, endTime)
                .set(NavRecord::getTotalDistance, mileage)
                .set(NavRecord::getTrackPoints, req.getTrack()));
        if (rows == 0) {
            throw BusinessException.conflict("该导航已结束，请勿重复提交");
        }

        record.setStatus(STATUS_FINISHED);
        record.setEndTime(endTime);
        record.setTotalDistance(mileage);
        record.setTrackPoints(req.getTrack());

        lastLocationCache.remove(record.getId());
        log.info("导航完成 navId={} userId={} mileage={}", record.getId(), record.getUserId(), mileage);

        return toHistoryVO(record, true);
    }

    /**
     * 中断导航：1 → 3，不保存轨迹与里程。并发保护同 {@link #finish}。
     */
    @Transactional
    public ApiVO.NavHistoryVO abort(NavDTO.AbortReq req) {
        NavRecord record = requireOwnedOngoing(req.getNavId());

        LocalDateTime endTime = LocalDateTime.now();
        int rows = navRecordMapper.update(null, new LambdaUpdateWrapper<NavRecord>()
                .eq(NavRecord::getId, req.getNavId())
                .eq(NavRecord::getStatus, STATUS_ONGOING)
                .set(NavRecord::getStatus, STATUS_ABORTED)
                .set(NavRecord::getEndTime, endTime)
                .setSql("total_distance = NULL, track_points = NULL"));
        if (rows == 0) {
            throw BusinessException.conflict("该导航已结束，请勿重复提交");
        }

        record.setStatus(STATUS_ABORTED);
        record.setEndTime(endTime);
        record.setTotalDistance(null);
        record.setTrackPoints(null);

        lastLocationCache.remove(record.getId());
        log.info("导航中断 navId={} userId={}", record.getId(), record.getUserId());

        return toHistoryVO(record, false);
    }

    /**
     * 历史记录分页查询（多级联查：用户 → 记录 → 轨迹点）。
     *
     * @param withTrack 是否返回完整轨迹（列表页通常不需要）
     */
    public ApiVO.PageVO<ApiVO.NavHistoryVO> history(long page, long size, Boolean withTrack) {
        Long userId = UserContext.userId();
        Page<NavRecord> p = new Page<>(page, size);
        Page<NavRecord> result = navRecordMapper.selectPage(p, new LambdaQueryWrapper<NavRecord>()
                .eq(NavRecord::getUserId, userId)
                .orderByDesc(NavRecord::getStartTime));

        boolean full = Boolean.TRUE.equals(withTrack);
        List<ApiVO.NavHistoryVO> records = new ArrayList<>();
        for (NavRecord r : result.getRecords()) {
            records.add(toHistoryVO(r, full));
        }

        return ApiVO.PageVO.<ApiVO.NavHistoryVO>builder()
                .records(records)
                .total(result.getTotal())
                .page(result.getCurrent())
                .size(result.getSize())
                .build();
    }

    /**
     * 单条记录详情（含完整轨迹）。
     */
    public ApiVO.NavHistoryVO detail(Long navId) {
        NavRecord record = navRecordMapper.selectById(navId);
        if (record == null) {
            throw BusinessException.notFound("导航记录不存在：" + navId);
        }
        Long userId = UserContext.userId();
        boolean admin = Integer.valueOf(UserContext.ROLE_ADMIN).equals(UserContext.require().getRole());
        if (!admin && !record.getUserId().equals(userId)) {
            throw BusinessException.forbidden("无权查看他人的导航记录");
        }
        return toHistoryVO(record, true);
    }

    /**
     * 校验：记录存在、属于当前用户、且处于进行中。
     */
    private NavRecord requireOwnedOngoing(Long navId) {
        NavRecord record = navRecordMapper.selectById(navId);
        if (record == null) {
            throw BusinessException.notFound("导航记录不存在：" + navId);
        }
        if (!record.getUserId().equals(UserContext.userId())) {
            throw BusinessException.forbidden("无权操作他人的导航记录");
        }
        if (!Integer.valueOf(STATUS_ONGOING).equals(record.getStatus())) {
            throw BusinessException.conflict("该导航已结束（当前状态 " + record.getStatus() + "），不能重复操作");
        }
        return record;
    }

    private ApiVO.NavHistoryVO toHistoryVO(NavRecord record, boolean withTrack) {
        String startName = poiName(record.getStartPoiId());
        String endName = poiName(record.getEndPoiId());
        int points = 0;
        if (StringUtils.hasText(record.getTrackPoints())) {
            try {
                JsonNode node = objectMapper.readTree(record.getTrackPoints());
                if (node.isArray()) {
                    points = node.size();
                }
            } catch (Exception e) {
                log.warn("轨迹 JSON 解析失败 navId={}", record.getId());
            }
        }

        return ApiVO.NavHistoryVO.builder()
                .id(record.getId())
                .startPoiId(record.getStartPoiId())
                .startPoiName(startName)
                .endPoiId(record.getEndPoiId())
                .endPoiName(endName)
                .startTime(record.getStartTime())
                .endTime(record.getEndTime())
                .status(record.getStatus())
                .mileage(record.getTotalDistance())
                .trackPoints(points)
                .withTrack(withTrack)
                .track(withTrack ? record.getTrackPoints() : null)
                .build();
    }

    private String poiName(Long poiId) {
        if (poiId == null) {
            return null;
        }
        Poi poi = poiMapper.selectById(poiId);
        return poi == null ? null : poi.getPoiName();
    }

    /**
     * 由轨迹点推算里程：逐点累加平面（x-z）欧氏距离。
     */
    private BigDecimal calcMileage(String trackJson) {
        try {
            JsonNode arr = objectMapper.readTree(trackJson);
            if (!arr.isArray() || arr.size() < 2) {
                return BigDecimal.ZERO;
            }
            double total = 0;
            JsonNode prev = arr.get(0);
            for (int i = 1; i < arr.size(); i++) {
                JsonNode cur = arr.get(i);
                double dx = cur.path("x").asDouble() - prev.path("x").asDouble();
                double dz = cur.path("z").asDouble() - prev.path("z").asDouble();
                total += Math.sqrt(dx * dx + dz * dz);
                prev = cur;
            }
            return BigDecimal.valueOf(total).setScale(2, RoundingMode.HALF_UP);
        } catch (Exception e) {
            log.warn("里程推算失败，按 0 处理", e);
            return BigDecimal.ZERO;
        }
    }
}
