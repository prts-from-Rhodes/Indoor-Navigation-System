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
}
