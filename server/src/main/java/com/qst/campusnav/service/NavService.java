package com.qst.campusnav.service;

import tools.jackson.databind.JsonNode;
import tools.jackson.databind.ObjectMapper;
import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.NavDTO;
import com.qst.campusnav.entity.NavRecord;
import com.qst.campusnav.entity.Poi;
import com.qst.campusnav.mapper.NavRecordMapper;
import com.qst.campusnav.mapper.PoiMapper;
import com.qst.campusnav.mapper.UserMapper;
import com.qst.campusnav.security.UserContext;
import com.qst.campusnav.vo.ApiVO;
import com.qst.campusnav.vo.NavHistoryRow;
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
        long ongoing = navRecordMapper.countOngoing(userId);
        if (ongoing > 0) {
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
     * <p>带 navId 解算：服务端对该会话内同一 MAC 的多轮 RSSI 做滑动窗口截尾平均
     * （参考 megagao/IndoorPos 的 RSSI 预处理），降噪后再参与三边定位。</p>
     */
    public ApiVO.LocationVO reportBeacon(NavDTO.BeaconReportReq req) {
        NavRecord record = requireOwnedOngoing(req.getNavId());
        ApiVO.LocationVO location = locateService.locate(record.getId(), req.getSignals());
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

        String trackJson = normalizeTrack(req.getTrack());
        BigDecimal mileage = resolveMileage(req.getMileage(), trackJson, req.getNavId());

        LocalDateTime endTime = LocalDateTime.now();
        int rows = navRecordMapper.finishIfOngoing(req.getNavId(), endTime, mileage, trackJson);
        if (rows == 0) {
            throw BusinessException.conflict("该导航已结束，请勿重复提交");
        }

        lastLocationCache.remove(record.getId());
        locateService.clear(record.getId());
        log.info("导航完成 navId={} userId={} mileage={}", record.getId(), record.getUserId(), mileage);

        // 回读一次联表结果，避免再单独查两次 POI 名称
        return toHistoryVO(navRecordMapper.selectHistoryById(req.getNavId()), true);
    }

    /**
     * 中断导航：1 → 3，不保存轨迹与里程。并发保护同 {@link #finish}。
     */
    @Transactional
    public ApiVO.NavHistoryVO abort(NavDTO.AbortReq req) {
        NavRecord record = requireOwnedOngoing(req.getNavId());

        LocalDateTime endTime = LocalDateTime.now();
        int rows = navRecordMapper.abortIfOngoing(req.getNavId(), endTime);
        if (rows == 0) {
            throw BusinessException.conflict("该导航已结束，请勿重复提交");
        }

        lastLocationCache.remove(record.getId());
        locateService.clear(record.getId());
        log.info("导航中断 navId={} userId={}", record.getId(), record.getUserId());

        return toHistoryVO(navRecordMapper.selectHistoryById(req.getNavId()), false);
    }

    /**
     * 历史记录分页查询（多级联查：用户 → 记录 → 轨迹点）。
     *
     * @param withTrack 是否返回完整轨迹（列表页通常不需要）
     */
    public ApiVO.PageVO<ApiVO.NavHistoryVO> history(long page, long size, Boolean withTrack) {
        Long userId = UserContext.userId();
        // 分页参数在 Service 侧收敛：页码从 1 起，单页上限 200（与原分页插件 maxLimit 一致）
        long current = Math.max(1, page);
        long pageSize = Math.min(Math.max(1, size), 200);
        long offset = (current - 1) * pageSize;

        long total = navRecordMapper.countHistory(userId);
        // 一次联表取回整页记录（含起终点名称），不再逐条回查 POI
        List<NavHistoryRow> rows = navRecordMapper.selectHistoryPage(userId, offset, pageSize);

        boolean full = Boolean.TRUE.equals(withTrack);
        List<ApiVO.NavHistoryVO> records = new ArrayList<>();
        for (NavHistoryRow r : rows) {
            records.add(toHistoryVO(r, full));
        }

        return ApiVO.PageVO.<ApiVO.NavHistoryVO>builder()
                .records(records)
                .total(total)
                .page(current)
                .size(pageSize)
                .build();
    }

    /**
     * 单条记录详情（含完整轨迹）。
     */
    public ApiVO.NavHistoryVO detail(Long navId) {
        NavHistoryRow row = navRecordMapper.selectHistoryById(navId);
        if (row == null) {
            throw BusinessException.notFound("导航记录不存在：" + navId);
        }
        Long userId = UserContext.userId();
        boolean admin = Integer.valueOf(UserContext.ROLE_ADMIN).equals(UserContext.require().getRole());
        if (!admin && !userId.equals(row.getUserId())) {
            throw BusinessException.forbidden("无权查看他人的导航记录");
        }
        return toHistoryVO(row, true);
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

    private ApiVO.NavHistoryVO toHistoryVO(NavHistoryRow record, boolean withTrack) {
        String startName = record.getStartPoiName();
        String endName = record.getEndPoiName();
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

    /**
     * 轨迹入库前的归一化：统一存成 JSON 文本，兼容三种入参写法。
     * <ul>
     *   <li>数组（手册约定）：{@code [[x,z],...]} 或 {@code [{"x","z"},...]} → 原样序列化</li>
     *   <li>字符串（老客户端）：{@code "[[x,z],...]"} → 取文本内容</li>
     * </ul>
     *
     * @return 可直接写入 t_nav_record.track_points 的 JSON 文本；无轨迹时返回 {@code null}
     */
    private String normalizeTrack(JsonNode track) {
        if (track == null || track.isNull()) {
            return null;
        }
        if (track.isTextual()) {
            String text = track.asText().trim();
            return text.isEmpty() ? null : text;
        }
        // 数组 / 对象：原样落库，保证存进去的就是合法 JSON
        return track.toString();
    }

    /**
     * 里程口径（联调手册 5.2）：
     * <ol>
     *   <li>有轨迹时以服务端按轨迹推算的里程为准；</li>
     *   <li>客户端也上报了里程且两者相差未超过 20%，采用客户端值（客户端采样率更高，更贴近真实路径）；</li>
     *   <li>相差超过 20%，判定客户端上报异常，强制以服务端为准并记 WARN，避免里程被虚报或漏算。</li>
     * </ol>
     */
    private BigDecimal resolveMileage(BigDecimal clientMileage, String trackJson, Long navId) {
        if (!StringUtils.hasText(trackJson)) {
            return clientMileage;
        }

        BigDecimal serverMileage = calcMileage(trackJson);
        // 轨迹点不足 2 个时服务端算不出里程，只能采信客户端值
        if (serverMileage.signum() <= 0) {
            return clientMileage;
        }
        if (clientMileage == null) {
            return serverMileage;
        }

        BigDecimal diff = clientMileage.subtract(serverMileage).abs();
        BigDecimal tolerance = serverMileage.multiply(new BigDecimal("0.20"));
        if (diff.compareTo(tolerance) > 0) {
            log.warn("里程复核不通过 navId={} 客户端={}m 服务端={}m 偏差超过 20%，以服务端为准",
                    navId, clientMileage, serverMileage);
            return serverMileage;
        }
        return clientMileage;
    }

    /**
     * 由轨迹点推算里程：逐点累加平面（x-z）欧氏距离。
     *
     * <p>同时兼容两种轨迹格式，避免任何一端改格式时静默算出 0：</p>
     * <ul>
     *   <li>紧凑数组（联调手册约定）：{@code [[x,z],[x,z],...]}</li>
     *   <li>对象数组（早期客户端实现）：{@code [{"x":1,"z":2},...]}</li>
     * </ul>
     * <p>无法识别的点会被跳过而不是整段按 0 处理，只有成功解析到至少 2 个点才算里程。</p>
     */
    private BigDecimal calcMileage(String trackJson) {
        try {
            JsonNode arr = objectMapper.readTree(trackJson);
            if (!arr.isArray() || arr.size() < 2) {
                return BigDecimal.ZERO;
            }

            double total = 0;
            int parsed = 0;
            double prevX = 0, prevZ = 0;
            for (int i = 0; i < arr.size(); i++) {
                JsonNode node = arr.get(i);
                double cx, cz;
                if (node.isArray() && node.size() >= 2) {
                    // 紧凑格式：[x, z]
                    cx = node.get(0).asDouble();
                    cz = node.get(1).asDouble();
                } else if (node.isObject() && node.has("x") && node.has("z")) {
                    // 对象格式：{"x": .., "z": ..}
                    cx = node.path("x").asDouble();
                    cz = node.path("z").asDouble();
                } else {
                    log.warn("轨迹点格式无法识别，已跳过 index={} 内容={}", i, node);
                    continue;
                }
                if (parsed > 0) {
                    total += Math.hypot(cx - prevX, cz - prevZ);
                }
                prevX = cx;
                prevZ = cz;
                parsed++;
            }

            if (parsed < 2) {
                return BigDecimal.ZERO;
            }
            return BigDecimal.valueOf(total).setScale(2, RoundingMode.HALF_UP);
        } catch (Exception e) {
            log.warn("里程推算失败，按 0 处理", e);
            return BigDecimal.ZERO;
        }
    }
}
