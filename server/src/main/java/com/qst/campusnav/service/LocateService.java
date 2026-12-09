package com.qst.campusnav.service;

import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.NavDTO;
import com.qst.campusnav.entity.Beacon;
import com.qst.campusnav.mapper.BeaconMapper;
import com.qst.campusnav.vo.ApiVO;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Service;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.Duration;
import java.time.LocalDateTime;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;

/**
 * 室内定位解算服务。
 *
 * <p>流程：MAC 匹配信标 → RSSI 平滑预处理 → RSSI 转平面距离（对数距离路径损耗模型 +
 * 高度补偿）→ 按楼层分组 → 三边定位（n≥4 时 C(n,3) 组合加权）→ 退化时 1/d² 加权质心。</p>
 *
 * <p>算法对照开源参考 megagao/IndoorPos：</p>
 * <ul>
 *   <li><b>RSSI 预处理</b>：参考实现对同一基站的 RSSI 排序后去掉两端极端值再取均值。
 *       本系统客户端每轮只上报单值，因此服务端按导航会话维护滑动窗口，
 *       对窗口内样本排序截尾平均，达到同等降噪效果，且不改变接口协议。</li>
 *   <li><b>高度补偿</b>：参考实现把直线距离按终端与基站的垂直差修正为平面距离，
 *       d_plane = √(d² - h²)。本系统信标高度取 t_beacon.z_pos，终端高度由
 *       {@code campusnav.locate.device-height} 配置。</li>
 *   <li><b>加权三边定位</b>：参考实现把 n 个基站枚举 C(n,3) 组合，每组单独解算后按
 *       Σd 的倒数加权（距离越大误差越大、权重越小）。本系统在 n≥4 时采用同样的
 *       组合加权；n=3 时退化为单一最小二乘解，与改动前一致。</li>
 * </ul>
 *
 * <p>红线（设计文档 uc-1）：无匹配信标或信号过弱时不伪造坐标（抛 400，不写缓存）；
 * 高频实时坐标不入库，仅最终轨迹入库。</p>
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class LocateService {

    private final BeaconMapper beaconMapper;

    /** 距 1 米处的参考 RSSI */
    @Value("${campusnav.locate.rssi-at-1m:-62.0}")
    private double rssiAt1m;

    /** 路径损耗指数 */
    @Value("${campusnav.locate.path-loss-exponent:2.3}")
    private double pathLossExponent;

    /**
     * 终端离地高度（米）。手持设备一般 1.0~1.4 m，实测时按携带方式调整。
     * 用于高度补偿：d_plane = √(d² - h²)，h 为信标与终端的垂直差。
     */
    @Value("${campusnav.locate.device-height:1.2}")
    private double deviceHeight;

    /** RSSI 平滑窗口大小：每个 MAC 保留最近 N 轮样本 */
    @Value("${campusnav.locate.smoothing-window:5}")
    private int smoothingWindow;

    /** 截尾比例：排序后两端各丢弃该比例的样本（窗口≥4 时生效） */
    @Value("${campusnav.locate.smoothing-trim-ratio:0.25}")
    private double smoothingTrimRatio;

    /** RSSI 下限，低于该值视为无效信号 */
    private static final double RSSI_FLOOR = -100.0;

    /** 平滑状态存活时限，超时的会话状态清理掉，防止无限增长 */
    private static final Duration STATE_TTL = Duration.ofHours(2);

    /**
     * 每个导航会话的 RSSI 平滑窗口：navId → (mac → 最近 N 轮 RSSI)。
     * 仅在 {@link #locate(Long, List)} 路径上使用；无 navId 的直接解算不做平滑。
     */
    private final Map<Long, SmoothingState> smoothingStates = new ConcurrentHashMap<>();

    private static final class SmoothingState {
        /** 信号层：mac → 最近 N 轮 RSSI */
        final Map<String, ArrayDeque<Double>> samples = new ConcurrentHashMap<>();
        /** 坐标层：最近 N 次解算的平面坐标 {东, 北} */
        final ArrayDeque<double[]> positions = new ArrayDeque<>();
        volatile LocalDateTime lastTouch = LocalDateTime.now();
    }

    /**
     * 不带会话的解算（兼容旧签名，不做 RSSI 平滑）。
     */
    public ApiVO.LocationVO locate(List<NavDTO.BeaconReportReq.Signal> signals) {
        return doLocate(null, signals);
    }

    /**
     * 按导航会话解算：对同一 MAC 的多轮 RSSI 做滑动窗口截尾平均后再解算。
     * 导航结束时调用方必须 {@link #clear(Long)} 释放平滑状态。
     */
    public ApiVO.LocationVO locate(Long navId, List<NavDTO.BeaconReportReq.Signal> signals) {
        return doLocate(navId, signals);
    }

    /** 释放某导航会话的平滑状态（完成 / 中断时调用）。 */
    public void clear(Long navId) {
        if (navId != null) {
            smoothingStates.remove(navId);
        }
    }

    /**
     * 解算当前位置。
     *
     * @param navId   导航记录 id；非空时启用 RSSI 平滑
     * @param signals 客户端上报的信号列表
     * @return 解算坐标（局部直角坐标系，单位米）
     */
    private ApiVO.LocationVO doLocate(Long navId, List<NavDTO.BeaconReportReq.Signal> signals) {
        if (signals == null || signals.isEmpty()) {
            throw BusinessException.badRequest("信号列表为空，无法解算");
        }
        sweepExpiredStates();

        List<String> macs = signals.stream()
                .map(s -> s.getMac().trim().toUpperCase())
                .distinct()
                .toList();

        List<Beacon> beacons = beaconMapper.selectEnabledByMacs(macs);

        if (beacons.isEmpty()) {
            throw BusinessException.badRequest("上报的 MAC 未匹配到任何已启用信标，请核对信标台账");
        }

        Map<String, Beacon> macToBeacon = new LinkedHashMap<>();
        for (Beacon b : beacons) {
            macToBeacon.put(b.getMacAddress().trim().toUpperCase(), b);
        }

        // 平滑状态（仅会话路径）
        SmoothingState state = null;
        if (navId != null) {
            state = smoothingStates.computeIfAbsent(navId, k -> new SmoothingState());
            state.lastTouch = LocalDateTime.now();
        }

        // 有效观测：RSSI 够强且能匹配到信标；先平滑再转平面距离
        List<Observation> observations = new ArrayList<>();
        for (NavDTO.BeaconReportReq.Signal s : signals) {
            Beacon b = macToBeacon.get(s.getMac().trim().toUpperCase());
            if (b == null || s.getRssi() == null || s.getRssi() < RSSI_FLOOR) {
                continue;
            }
            double rssi = state == null
                    ? s.getRssi()
                    : pushAndTrimMean(state, s.getMac().trim().toUpperCase(), s.getRssi());
            double distance = rssiToPlaneDistance(rssi, b);
            observations.add(new Observation(b, distance, rssi));
        }

        if (observations.isEmpty()) {
            throw BusinessException.badRequest("信号强度过弱（均低于 " + RSSI_FLOOR + " dBm），无法解算");
        }

        // 按楼层分组，取观测数最多的楼层（同一时刻只可能在一个楼层）
        Map<Long, List<Observation>> byFloor = new LinkedHashMap<>();
        for (Observation o : observations) {
            byFloor.computeIfAbsent(o.beacon.getFloorId(), k -> new ArrayList<>()).add(o);
        }
        List<Observation> group = byFloor.values().stream()
                .max(Comparator.comparingInt(List::size))
                .orElseThrow();

        group.sort(Comparator.comparingDouble(o -> o.distance));
        Long floorId = group.get(0).beacon.getFloorId();

        // 红线（联调手册 4.3）：有效信标少于 3 个时二维平面无唯一解，
        // 必须显式报「精度不足」，不能用加权质心凑一个看起来合理的坐标。
        // 早先的实现会返回 weighted_centroid，客户端无法区分「真解」和「猜的」，
        // 属于静默失真，这里改为直接拒绝。
        if (group.size() < 3) {
            throw BusinessException.badRequest(
                    "有效信标 " + group.size() + " 个，少于 3 个，定位精度不足，请靠近信标后重试");
        }

        double[] xz;
        String algorithm;
        xz = weightedTrilateration(group);
        algorithm = group.size() >= 4 ? "trilateration_combo_weighted" : "trilateration";
        if (xz == null) {
            // 信标数够但几何共线（二维无唯一解）时的兜底：按 1/d² 距离加权质心，
            // 至少能给出沿信标布设方向的可信近似，不会跳到走廊尽头。
            xz = weightedCentroid(group);
            algorithm = "weighted_centroid";
            log.warn("三边定位退化（信标数={}，几何共线），改用距离加权质心近似：({}, {})",
                    group.size(), xz[0], xz[1]);
        }

        // 精度估计基于「原始解算点」，不受后续位置平滑影响
        double accuracy = rmsResidual(xz, group);

        // 位置滑动平均：会话内保留最近 N 次解算结果取均值，抑制单轮 RSSI 抖动导致的坐标跳动。
        // 代价是位置存在约 (N-1)/2 轮的滞后，对 1 Hz 上报而言约 2 秒，室内步行可接受。
        if (state != null) {
            xz = smoothPosition(state, xz);
        }

        log.debug("定位解算完成 floorId={} 信标数={} 算法={} 精度={}m 结果=({}, {})",
                floorId, group.size(), algorithm, accuracy, xz[0], xz[1]);

        // 高度取参与解算信标的平均高度（表里是 z_pos，对应场景 Y 轴）
        double height = group.stream().mapToDouble(o -> o.beacon.getZPos().doubleValue()).average().orElse(0);

        return ApiVO.LocationVO.builder()
                .floorId(floorId)
                .x(scale(xz[0]))
                .y(scale(height))
                .z(scale(xz[1]))
                .source("ble")
                .algorithm(algorithm)
                .beaconCount(group.size())
                .accuracy(scale(accuracy))
                .timestamp(LocalDateTime.now())
                .build();
    }

    /**
     * 位置滑动平均：把本次解算点压入会话窗口，返回窗口内均值。
     * <p>与 RSSI 截尾平均是两级独立的滤波：前者在「信号层」降噪，后者在「坐标层」降噪，
     * 都对齐联调手册「客户端上报的原始信号需做滑动平均，服务端不得直接拿单帧解算」的要求。</p>
     */
    private double[] smoothPosition(SmoothingState state, double[] point) {
        synchronized (state.positions) {
            state.positions.addLast(new double[]{point[0], point[1]});
            while (state.positions.size() > smoothingWindow) {
                state.positions.removeFirst();
            }
            double sumX = 0, sumZ = 0;
            for (double[] p : state.positions) {
                sumX += p[0];
                sumZ += p[1];
            }
            int n = state.positions.size();
            return new double[]{sumX / n, sumZ / n};
        }
    }

    /**
     * 定位精度估计：各信标「观测距离」与「解算点到该信标的几何距离」之差的均方根。
     * <p>物理含义是本次观测与几何模型的一致程度，残差越小越可信。
     * 常见量级：布设良好 0.3~0.8 m，遮挡严重 2 m 以上。</p>
     */
    private double rmsResidual(double[] point, List<Observation> group) {
        double sum = 0;
        for (Observation o : group) {
            double dx = point[0] - o.beacon.getXPos().doubleValue();
            double dy = point[1] - o.beacon.getYPos().doubleValue();
            double r = Math.hypot(dx, dy) - o.distance;
            sum += r * r;
        }
        return Math.sqrt(sum / group.size());
    }

    /**
     * 向平滑窗口写入本轮 RSSI，并返回截尾平均后的有效值。
     * <p>做法对齐 megagao/IndoorPos：排序后去掉两端极端值再取平均，
     * 只是参考实现处理的是同一时刻的 100 个样本，这里处理的是滑动窗口内的 N 轮样本。</p>
     */
    private double pushAndTrimMean(SmoothingState state, String mac, double rssi) {
        ArrayDeque<Double> deque = state.samples.computeIfAbsent(mac, k -> new ArrayDeque<>());
        // 同一导航会话理论上串行上报，但并发请求仍可能同时写同一个 deque，这里串行化
        synchronized (deque) {
            deque.addLast(rssi);
            while (deque.size() > smoothingWindow) {
                deque.removeFirst();
            }
            List<Double> sorted = new ArrayList<>(deque);
            sorted.sort(Comparator.naturalOrder());

            // 窗口不足 4 时两端截尾没有意义，直接平均
            if (sorted.size() < 4) {
                return sorted.stream().mapToDouble(Double::doubleValue).average().orElse(rssi);
            }
            int trim = (int) Math.floor(sorted.size() * smoothingTrimRatio);
            int from = Math.min(trim, sorted.size() / 2);
            int to = Math.max(sorted.size() - trim, from + 1);
            double sum = 0;
            int n = 0;
            for (int i = from; i < to; i++) {
                sum += sorted.get(i);
                n++;
            }
            return sum / n;
        }
    }

    /**
     * RSSI 转距离（对数距离路径损耗模型）。
     * <p>保留直线距离版本，供标定与外部测试使用。</p>
     */
    public double rssiToDistance(double rssi) {
        return Math.pow(10, (rssiAt1m - rssi) / (10 * pathLossExponent));
    }

    /**
     * RSSI 转平面距离：先做对数距离模型，再做高度补偿 d_plane = √(d² - h²)。
     * <p>h 为信标高度（z_pos）与终端高度之差；h ≥ d 时说明信号与距离模型明显矛盾，
     * 取最小平面距离 0.3 m，避免负开方。</p>
     */
    public double rssiToPlaneDistance(double rssi, Beacon beacon) {
        double d = rssiToDistance(rssi);
        double h = Math.abs(beacon.getZPos().doubleValue() - deviceHeight);
        double planeSq = d * d - h * h;
        double plane = planeSq > 0 ? Math.sqrt(planeSq) : 0.3;
        return plane;
    }

    /**
     * 加权三边定位（n≥4 时枚举 C(n,3) 组合）。
     * <p>对齐 megagao/IndoorPos 3.2.2：每组三个信标单独解算，然后按 Σd 的倒数加权
     * （距离越大误差越大、权重越小），加权平均得到最终坐标。n=3 时只有一组，
     * 与改动前的单一最小二乘解一致。</p>
     *
     * @return 平面坐标 {东, 北}；所有组合共线时返回 {@code null}
     */
    private double[] weightedTrilateration(List<Observation> group) {
        int n = group.size();
        if (n == 3) {
            return trilateration(group);
        }

        double sumW = 0, east = 0, north = 0;
        int solved = 0;
        for (int i = 0; i < n - 2; i++) {
            for (int j = i + 1; j < n - 1; j++) {
                for (int k = j + 1; k < n; k++) {
                    List<Observation> combo = List.of(group.get(i), group.get(j), group.get(k));
                    double[] p = trilateration(combo);
                    if (p == null) {
                        continue;
                    }
                    double sumD = combo.get(0).distance + combo.get(1).distance + combo.get(2).distance;
                    double w = 1.0 / Math.max(sumD, 1e-4);
                    sumW += w;
                    east += w * p[0];
                    north += w * p[1];
                    solved++;
                }
            }
        }
        if (solved == 0) {
            return null;
        }
        log.debug("组合加权三边定位：{} 组有效 / 共 {} 组", solved, n * (n - 1) * (n - 2) / 6);
        return new double[]{east / sumW, north / sumW};
    }

    /**
     * 最小二乘三边定位（仅解层内平面两个维度：东向 x_pos、北向 y_pos）。
     * <p>以第一个观测点为参考线性化，构造 A·p = b，再解正规方程 AᵀA·p = Aᵀb。</p>
     *
     * @return 平面坐标 {东, 北}；信标共线导致矩阵奇异时返回 {@code null}，由调用方走退化路径
     */
    private double[] trilateration(List<Observation> group) {
        Observation ref = group.get(0);
        int m = group.size() - 1;

        double a11 = 0, a12 = 0, a22 = 0, b1 = 0, b2 = 0;

        for (int i = 1; i <= m; i++) {
            Observation o = group.get(i);
            double ox = o.beacon.getXPos().doubleValue();
            double oy = o.beacon.getYPos().doubleValue();
            double rx = ref.beacon.getXPos().doubleValue();
            double ry = ref.beacon.getYPos().doubleValue();

            double ax = 2 * (ox - rx);
            double ay = 2 * (oy - ry);
            double bx = ref.distance * ref.distance - o.distance * o.distance
                    + ox * ox - rx * rx
                    + oy * oy - ry * ry;

            // 累加 AᵀA 与 Aᵀb
            a11 += ax * ax;
            a12 += ax * ay;
            a22 += ay * ay;
            b1 += ax * bx;
            b2 += ay * bx;
        }

        double det = a11 * a22 - a12 * a12;
        if (Math.abs(det) < 1e-9) {
            // 信标共线，平面无唯一解
            return null;
        }

        double east = (a22 * b1 - a12 * b2) / det;
        double north = (a11 * b2 - a12 * b1) / det;
        return new double[]{east, north};
    }

    /**
     * 距离加权质心：权重取 1/d²，距离越近权重越大。
     * <p>用于信标不足 3 个或共线时的近似定位，比「直接取最近信标」平滑，
     * 且结果一定落在参与解算的信标之间，不会跳到走廊尽头。</p>
     */
    private double[] weightedCentroid(List<Observation> group) {
        if (group.size() == 1) {
            Observation only = group.get(0);
            return new double[]{only.beacon.getXPos().doubleValue(), only.beacon.getYPos().doubleValue()};
        }
        double sumW = 0, east = 0, north = 0;
        for (Observation o : group) {
            double w = 1.0 / Math.max(o.distance * o.distance, 1e-4);
            sumW += w;
            east += w * o.beacon.getXPos().doubleValue();
            north += w * o.beacon.getYPos().doubleValue();
        }
        return new double[]{east / sumW, north / sumW};
    }

    private void sweepExpiredStates() {
        LocalDateTime cutoff = LocalDateTime.now().minus(STATE_TTL);
        smoothingStates.entrySet().removeIf(e -> e.getValue().lastTouch.isBefore(cutoff));
    }

    private BigDecimal scale(double v) {
        return BigDecimal.valueOf(v).setScale(3, RoundingMode.HALF_UP);
    }

    /** 一次观测：信标 + 估算平面距离 */
    private static class Observation {
        final Beacon beacon;
        final double distance;
        @SuppressWarnings("unused")
        final double rssi;

        Observation(Beacon beacon, double distance, double rssi) {
            this.beacon = beacon;
            this.distance = distance;
            this.rssi = rssi;
        }
    }
}
