package com.qst.campusnav.dto;

import jakarta.validation.constraints.DecimalMax;
import jakarta.validation.constraints.DecimalMin;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotEmpty;
import jakarta.validation.constraints.NotNull;
import lombok.Data;
import tools.jackson.databind.JsonNode;

import java.math.BigDecimal;
import java.util.List;

/**
 * 导航业务 DTO：发起 / 上报信号 / 结束 / 中断。
 */
public class NavDTO {

    /** 发起导航 */
    @Data
    public static class StartReq {
        @NotNull(message = "终点 POI 不能为空")
        private Long endPoiId;

        /** 起点 POI，可为空（表示从当前位置出发） */
        private Long startPoiId;

        /** 起点坐标，可为空 */
        private BigDecimal startX;
        private BigDecimal startZ;
    }

    /** 上报 BLE 信号，触发服务端解算 */
    @Data
    public static class BeaconReportReq {
        @NotNull(message = "导航记录 id 不能为空")
        private Long navId;

        @NotEmpty(message = "信号列表不能为空")
        private List<Signal> signals;

        @Data
        public static class Signal {
            @NotBlank(message = "信标 MAC 不能为空")
            private String mac;

            /** 信号强度 dBm，典型值 -30 ~ -100 */
            @NotNull(message = "RSSI 不能为空")
            @DecimalMin(value = "-120", message = "RSSI 超出合理范围")
            @DecimalMax(value = "0", message = "RSSI 超出合理范围")
            private Double rssi;
        }
    }

    /** 正常完成导航 */
    @Data
    public static class FinishReq {
        @NotNull(message = "导航记录 id 不能为空")
        private Long navId;

        /** 里程（米），为空则由轨迹推算 */
        private BigDecimal mileage;

        /**
         * 轨迹点。按联调手册约定传紧凑数组 {@code [[x,z],[x,z],...]}；
         * 为兼容老客户端，同时接受对象数组 {@code [{"x":..,"z":..},...]}
         * 与「已序列化好的 JSON 字符串」两种写法。
         * <p>用 {@link JsonNode} 接收而不是 String，是因为 String 遇到数组会直接
         * 抛 HttpMessageNotReadableException（500），客户端拿不到任何有效提示。</p>
         */
        private JsonNode track;
    }

    /** 中断导航 */
    @Data
    public static class AbortReq {
        @NotNull(message = "导航记录 id 不能为空")
        private Long navId;
    }
}
