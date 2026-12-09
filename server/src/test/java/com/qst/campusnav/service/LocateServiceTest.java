package com.qst.campusnav.service;

import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.NavDTO;
import com.qst.campusnav.entity.Beacon;
import com.qst.campusnav.mapper.BeaconMapper;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.springframework.test.util.ReflectionTestUtils;

import java.math.BigDecimal;
import java.util.List;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;
import static org.mockito.ArgumentMatchers.anyList;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.when;

/**
 * 定位解算单元测试。
 *
 * <p>只验证纯计算逻辑，不启动 Spring 容器、不连数据库：
 * 对数距离路径损耗模型、高度补偿、异常分支。</p>
 */
class LocateServiceTest {

    private LocateService locateService;
    private BeaconMapper beaconMapper;

    @BeforeEach
    void setUp() {
        beaconMapper = mock(BeaconMapper.class);
        locateService = new LocateService(beaconMapper);
        // 构造器只注入 Mapper，@Value 参数用反射补齐（与 application.yml 默认值一致）
        ReflectionTestUtils.setField(locateService, "rssiAt1m", -62.0);
        ReflectionTestUtils.setField(locateService, "pathLossExponent", 2.3);
        ReflectionTestUtils.setField(locateService, "deviceHeight", 1.2);
        ReflectionTestUtils.setField(locateService, "smoothingWindow", 5);
        ReflectionTestUtils.setField(locateService, "smoothingTrimRatio", 0.25);
    }

    @Test
    @DisplayName("参考点 RSSI 应换算为 1 米")
    void referenceRssiEqualsOneMeter() {
        assertEquals(1.0, locateService.rssiToDistance(-62.0), 1e-6);
    }

    @Test
    @DisplayName("RSSI 越弱，换算距离越大")
    void weakerRssiMeansLongerDistance() {
        double near = locateService.rssiToDistance(-62.0);
        double far = locateService.rssiToDistance(-80.0);
        assertTrue(far > near, "RSSI -80 的距离应大于 -62");
    }

    @Test
    @DisplayName("高度补偿后平面距离应小于直线距离")
    void heightCompensationShrinksDistance() {
        Beacon beacon = new Beacon();
        beacon.setZPos(new BigDecimal("2.0"));   // 与终端 1.2m 的垂直差 h = 0.8
        // 直线 1.0m → 平面 √(1²-0.8²) = 0.6m
        assertEquals(0.6, locateService.rssiToPlaneDistance(-62.0, beacon), 1e-6);
    }

    @Test
    @DisplayName("垂直差大于直线距离时回退到下限值")
    void heightCompensationFallsBackWhenZero() {
        Beacon beacon = new Beacon();
        beacon.setZPos(new BigDecimal("3.0"));   // h = 1.8 > 直线 1.0m
        assertEquals(0.3, locateService.rssiToPlaneDistance(-62.0, beacon), 1e-6);
    }

    @Test
    @DisplayName("空信号列表应抛 400，不伪造坐标")
    void emptySignalsRejected() {
        BusinessException ex = assertThrows(BusinessException.class,
                () -> locateService.locate(List.of()));
        assertEquals(400, ex.getCode());
    }

    @Test
    @DisplayName("MAC 未匹配到信标应抛 400")
    void unknownMacRejected() {
        when(beaconMapper.selectEnabledByMacs(anyList())).thenReturn(List.of());

        NavDTO.BeaconReportReq.Signal signal = new NavDTO.BeaconReportReq.Signal();
        signal.setMac("AA:BB:CC:DD:EE:FF");
        signal.setRssi(-65.0);

        BusinessException ex = assertThrows(BusinessException.class,
                () -> locateService.locate(List.of(signal)));
        assertEquals(400, ex.getCode());
    }

    @Test
    @DisplayName("有效信标不足 3 个应抛 400「精度不足」，不返回伪坐标")
    void fewerThanThreeBeaconsRejected() {
        when(beaconMapper.selectEnabledByMacs(anyList()))
                .thenReturn(List.of(beacon(1L, "AA:BB:CC:DD:EE:01", 10.0, 10.0),
                        beacon(2L, "AA:BB:CC:DD:EE:02", 14.0, 10.0)));

        List<NavDTO.BeaconReportReq.Signal> signals = List.of(
                signal("AA:BB:CC:DD:EE:01", -60.0),
                signal("AA:BB:CC:DD:EE:02", -64.0));

        BusinessException ex = assertThrows(BusinessException.class,
                () -> locateService.locate(signals));
        assertEquals(400, ex.getCode());
        assertTrue(ex.getMessage().contains("精度不足"),
                "提示语应包含「精度不足」，实际：" + ex.getMessage());
    }

    @Test
    @DisplayName("3 个信标能解算并给出 accuracy")
    void threeBeaconsProduceAccuracy() {
        when(beaconMapper.selectEnabledByMacs(anyList()))
                .thenReturn(List.of(beacon(1L, "AA:BB:CC:DD:EE:01", 10.0, 10.0),
                        beacon(2L, "AA:BB:CC:DD:EE:02", 14.0, 10.0),
                        beacon(3L, "AA:BB:CC:DD:EE:03", 12.0, 14.0)));

        List<NavDTO.BeaconReportReq.Signal> signals = List.of(
                signal("AA:BB:CC:DD:EE:01", -60.0),
                signal("AA:BB:CC:DD:EE:02", -62.0),
                signal("AA:BB:CC:DD:EE:03", -64.0));

        var location = locateService.locate(signals);

        assertEquals("trilateration", location.getAlgorithm());
        assertEquals(3, location.getBeaconCount());
        assertTrue(location.getAccuracy() != null && location.getAccuracy().signum() >= 0,
                "accuracy 应为非负数值");
        // 非共线布设下解算点应落在信标围成的区域内
        assertTrue(location.getX().doubleValue() > 8 && location.getX().doubleValue() < 16);
        assertTrue(location.getZ().doubleValue() > 8 && location.getZ().doubleValue() < 16);
    }

    private static Beacon beacon(Long id, String mac, double x, double y) {
        Beacon b = new Beacon();
        b.setId(id);
        b.setMacAddress(mac);
        b.setFloorId(2L);
        b.setXPos(BigDecimal.valueOf(x));
        b.setYPos(BigDecimal.valueOf(y));
        b.setZPos(BigDecimal.valueOf(2.0));
        b.setStatus(1);
        return b;
    }

    private static NavDTO.BeaconReportReq.Signal signal(String mac, double rssi) {
        NavDTO.BeaconReportReq.Signal s = new NavDTO.BeaconReportReq.Signal();
        s.setMac(mac);
        s.setRssi(rssi);
        return s;
    }
}
