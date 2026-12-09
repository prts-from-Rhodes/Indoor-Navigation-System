package com.qst.campusnav.vo;

import lombok.AllArgsConstructor;
import lombok.Builder;
import lombok.Data;
import lombok.NoArgsConstructor;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.List;

/**
 * 响应视图对象。
 */
public class ApiVO {

    /** 登录成功返回 */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class LoginVO {
        private String token;
        private String tokenType;
        /** token 有效期（秒） */
        private Long expiresIn;
        /**
         * 服务端当前时间（毫秒时间戳）。
         * <p>客户端用它校正本地时钟，再据此推算 token 剩余有效期，
         * 避免手机 / PC 时钟漂移导致的「本地认为没过期、服务端已判 401」。</p>
         */
        private Long serverTime;
        private Long userId;
        private String username;
        private String realName;
        private Integer role;
    }

    /** 当前位置（室内解算 / 室外 GPS 映射后） */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class LocationVO {
        private Long floorId;
        private BigDecimal x;
        private BigDecimal y;
        private BigDecimal z;
        /** 定位来源：ble 室内解算 / gps 室外 */
        private String source;
        /**
         * 本次解算使用的算法：trilateration（3 信标最小二乘）/
         * trilateration_combo_weighted（≥4 信标 C(n,3) 组合加权）/
         * weighted_centroid（退化兜底，1/d² 加权质心）
         */
        private String algorithm;
        private LocalDateTime timestamp;
        /** 参与解算的信标数量 */
        private Integer beaconCount;
        /**
         * 解算精度估计（米）：各信标「观测距离」与「到解算点的几何距离」的均方根残差。
         * <p>残差越大说明观测与几何模型越不一致，客户端可据此决定是否提示用户原地停留重采。</p>
         */
        private BigDecimal accuracy;
    }

    /** 发起导航返回 */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class NavStartVO {
        private Long navId;
        private Integer status;
        private Long startPoiId;
        private String startPoiName;
        private Long endPoiId;
        private String endPoiName;
        private Long endFloorId;
        private BigDecimal endPoiX;
        private BigDecimal endPoiY;
        private BigDecimal endPoiZ;
        private LocalDateTime startTime;
    }

    /** 历史记录列表项（多级联查：用户 → 记录 → 轨迹点） */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class NavHistoryVO {
        private Long id;
        private Long startPoiId;
        private String startPoiName;
        private Long endPoiId;
        private String endPoiName;
        private LocalDateTime startTime;
        private LocalDateTime endTime;
        private Integer status;
        private BigDecimal mileage;
        /** 轨迹点数量 */
        private Integer trackPoints;
        /** 是否携带完整轨迹 */
        private Boolean withTrack;
        private String track;
    }

    /** 课表条目 */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class ScheduleVO {
        private Long id;
        private String courseCode;
        private String courseName;
        private String teacherName;
        private Integer weekDay;
        private String startTime;
        private String endTime;
        private Integer weekStart;
        private Integer weekEnd;
        private Long poiId;
        private String classroomName;
        private String building;
        private Integer floorNo;
    }

    /** 教室实时状态 */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class ClassroomStatusVO {
        private Long poiId;
        private String classroomName;
        /** busy 上课 / idle 空闲 */
        private String status;
        private String statusText;
        private String courseName;
        private String teacherName;
        private String timeRange;
        /** 距离上课还有多少分钟，正在上课时为 0 */
        private Long minutesToStart;
    }

    /** 楼层（客户端据此异步加载 3D 模型） */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class FloorVO {
        private Long id;
        private String buildingName;
        private Integer floorNum;
        private String floorName;
        /** Addressables 资源地址 */
        private String mapFile;
        private BigDecimal mapWidth;
        private BigDecimal mapHeight;
    }

    /** POI 视图（含楼层信息，便于客户端直接渲染） */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class PoiVO {
        private Long id;
        private String name;
        private String category;
        private Long floorId;
        private String building;
        private Integer floorNo;
        private BigDecimal x;
        private BigDecimal y;
        private BigDecimal z;
        private String description;
        /** 录入的管理员 id */
        private Long uploaderId;
        /** 3 已生效 / 0 已停用 */
        private Integer auditStatus;
    }

    /** 信标台账视图（含楼层信息，便于客户端直接渲染台账列表） */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class BeaconVO {
        private Long id;
        /** 信标编号，如 SL-4-01 */
        private String code;
        /** MAC 地址，定位观测匹配台账的唯一依据 */
        private String mac;
        private Long floorId;
        private String building;
        private Integer floorNo;
        /** 东向坐标（米） */
        private BigDecimal x;
        /** 高度（米） */
        private BigDecimal y;
        /** 北向坐标（米） */
        private BigDecimal z;
        /** 1 在网 / 0 停用 */
        private Integer status;
        /** 状态文案：在网 / 停用 */
        private String statusText;
        private LocalDate installDate;
    }

    /** 分页结果 */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class PageVO<T> {
        private List<T> records;
        private Long total;
        private Long page;
        private Long size;
    }

    /** 课程导入结果：按课程代码 upsert 后的统计 */
    @Data
    @Builder
    @NoArgsConstructor
    @AllArgsConstructor
    public static class CourseImportVO {
        /** 本批提交的课程条数 */
        private Integer total;
        /** 新增条数 */
        private Integer inserted;
        /** 更新条数 */
        private Integer updated;
        /** 处理后仍有效的课程 id，按提交顺序 */
        private List<Long> courseIds;
    }
}
