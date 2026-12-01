package com.qst.campusnav.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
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
import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/**
 * 室内定位解算服务。
 * <p>流程：MAC 匹配信标 → RSSI 转距离（对数距离路径损耗模型）→ 按楼层分组 → 最小二乘三边定位。</p>
 * <p>路径损耗模型：d = 10^((P1m - RSSI) / (10 * n))，P1m 与 n 由现场实测标定（见 application.yml）。</p>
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

    /** RSSI 下限，低于该值视为无效信号 */
    private static final double RSSI_FLOOR = -100.0;

    /**
     * 解算当前位置。
     *
     * @param signals 客户端上报的信号列表
     * @return 解算坐标（局部直角坐标系，单位米）
     */
    public ApiVO.LocationVO locate(List<NavDTO.BeaconReportReq.Signal> signals) {
        if (signals == null || signals.isEmpty()) {
            throw BusinessException.badRequest("信号列表为空，无法解算");
        }

        List<String> macs = signals.stream()
                .map(s -> s.getMac().trim().toUpperCase())
                .distinct()
                .toList();

        List<Beacon> beacons = beaconMapper.selectList(new LambdaQueryWrapper<Beacon>()
                .in(Beacon::getMacAddress, macs)
                .eq(Beacon::getStatus, 1));

        if (beacons.isEmpty()) {
            throw BusinessException.badRequest("上报的 MAC 未匹配到任何已启用信标，请核对信标台账");
        }

        Map<String, Beacon> macToBeacon = new LinkedHashMap<>();
        for (Beacon b : beacons) {
            macToBeacon.put(b.getMacAddress().trim().toUpperCase(), b);
        }

        // 有效观测：RSSI 够强且能匹配到信标
        List<Observation> observations = new ArrayList<>();
        for (NavDTO.BeaconReportReq.Signal s : signals) {
            Beacon b = macToBeacon.get(s.getMac().trim().toUpperCase());
            if (b == null || s.getRssi() == null || s.getRssi() < RSSI_FLOOR) {
                continue;
            }
            double distance = rssiToDistance(s.getRssi());
            observations.add(new Observation(b, distance, s.getRssi()));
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

        double[] xz = null;
        if (group.size() >= 3) {
            xz = trilateration(group);
            if (xz != null) {
                log.debug("三边定位解算完成 floorId={} 信标数={} 结果=({}, {})",
                        floorId, group.size(), xz[0], xz[1]);
            }
        }
        if (xz == null) {
            // 退化路径：信标不足 3 个，或同层信标共线（det≈0，二维无唯一解）。
            // 按 1/d² 做距离加权质心，至少能给出沿信标布设方向的可信近似。
            xz = weightedCentroid(group);
            log.warn("三边定位退化（信标数={}），改用距离加权质心近似：({}, {})",
                    group.size(), xz[0], xz[1]);
        }

        // 高度取参与解算信标的平均高度（表里是 z_pos，对应场景 Y 轴）
        double height = group.stream().mapToDouble(o -> o.beacon.getZPos().doubleValue()).average().orElse(0);

        return ApiVO.LocationVO.builder()
                .floorId(floorId)
                .x(scale(xz[0]))
                .y(scale(height))
                .z(scale(xz[1]))
                .source("ble")
                .beaconCount(group.size())
                .timestamp(LocalDateTime.now())
                .build();
    }

    /**
     * RSSI 转距离（对数距离路径损耗模型）。
     */
    public double rssiToDistance(double rssi) {
        return Math.pow(10, (rssiAt1m - rssi) / (10 * pathLossExponent));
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

    private BigDecimal scale(double v) {
        return BigDecimal.valueOf(v).setScale(3, RoundingMode.HALF_UP);
    }

    /** 一次观测：信标 + 估算距离 */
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
