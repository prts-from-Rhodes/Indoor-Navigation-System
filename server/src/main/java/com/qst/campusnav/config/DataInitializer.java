package com.qst.campusnav.config;

import com.qst.campusnav.entity.Beacon;
import com.qst.campusnav.entity.Course;
import com.qst.campusnav.entity.Floor;
import com.qst.campusnav.entity.Poi;
import com.qst.campusnav.entity.Schedule;
import com.qst.campusnav.entity.User;
import com.qst.campusnav.mapper.BeaconMapper;
import com.qst.campusnav.mapper.CourseMapper;
import com.qst.campusnav.mapper.FloorMapper;
import com.qst.campusnav.mapper.PoiMapper;
import com.qst.campusnav.mapper.ScheduleMapper;
import com.qst.campusnav.mapper.UserMapper;
import com.qst.campusnav.security.UserContext;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.boot.CommandLineRunner;
import org.springframework.security.crypto.password.PasswordEncoder;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;

/**
 * 首次启动时导入演示数据（幂等：库中已有用户则跳过）。
 * <p>数据来源：assets/beacon-ledger.xlsx 信标台账（双理楼 4/5 层共 7 个信标）+
 * 需求文档中的演示账号约定。</p>
 */
@Slf4j
@Component
@RequiredArgsConstructor
public class DataInitializer implements CommandLineRunner {

    private final UserMapper userMapper;
    private final FloorMapper floorMapper;
    private final PoiMapper poiMapper;
    private final BeaconMapper beaconMapper;
    private final CourseMapper courseMapper;
    private final ScheduleMapper scheduleMapper;
    private final PasswordEncoder passwordEncoder;

    /** 当前初始化的管理员 id，用作 POI 的 uploader_id */
    private Long adminId;

    @Override
    @Transactional
    public void run(String... args) {
        Long userCount = userMapper.selectCount(null);
        if (userCount != null && userCount > 0) {
            log.info("检测到已有 {} 个用户，跳过演示数据初始化", userCount);
            return;
        }

        log.info("=== 开始导入演示数据 ===");

        // 1. 演示账号（角色口径见设计文档 2.1.1：1 管理员 / 2 学生 / 3 老师）
        User admin = user("admin", "系统管理员", UserContext.ROLE_ADMIN);
        User teacher = user("teacher", "张老师", UserContext.ROLE_TEACHER);
        User student = user("student", "李同学", UserContext.ROLE_STUDENT);
        this.adminId = admin.getId();

        // 2. 楼层：双理楼 4 层、5 层
        Floor f4 = floor("双理楼", 4, "四楼", 60, 30);
        Floor f5 = floor("双理楼", 5, "五楼", 60, 30);

        // 3. POI：每层 3 间教室 + 卫生间 + 楼梯
        Poi r401 = poi("401 教室", "classroom", f4.getId(), 331.5, 14.66, 20.43, "四楼东侧");
        Poi r402 = poi("402 教室", "classroom", f4.getId(), 341.5, 14.64, 19.43, "四楼中部");
        Poi r403 = poi("403 教室", "classroom", f4.getId(), 351.5, 14.40, 18.43, "四楼西侧");
        poi("四楼卫生间", "toilet", f4.getId(), 346.0, 14.50, 22.00, null);
        poi("四楼楼梯间", "stairs", f4.getId(), 326.5, 14.50, 20.00, "连接室外与五楼");

        Poi r501 = poi("501 教室", "classroom", f5.getId(), 331.5, 18.91, 20.43, "五楼东侧");
        Poi r502 = poi("502 教室", "classroom", f5.getId(), 341.5, 18.80, 19.43, "五楼中部");
        Poi r503 = poi("503 教室", "classroom", f5.getId(), 351.5, 18.96, 18.43, "五楼西侧");
        poi("五楼卫生间", "toilet", f5.getId(), 346.0, 18.85, 22.00, null);
        poi("五楼楼梯间", "stairs", f5.getId(), 326.5, 18.85, 20.00, "连接四楼与室外");

        // 4. 信标：严格来自现场台账（assets/beacon-ledger.xlsx）
        LocalDate install = LocalDate.of(2026, 11, 29);
        beacon("SL-4-01", "48:87:2D:9E:6D:F7", f4.getId(), 331.5, 14.66, 20.43, install);
        beacon("SL-4-02", "48:87:2D:9E:6E:35", f4.getId(), 341.5, 14.64, 19.43, install);
        beacon("SL-4-03", "48:87:2D:9E:81:D7", f4.getId(), 351.5, 14.40, 18.43, install);
        beacon("SL-5-01", "48:87:2D:9E:6B:34", f5.getId(), 331.5, 18.91, 20.43, install);
        beacon("SL-5-02", "48:87:2D:9E:6B:35", f5.getId(), 341.5, 18.80, 19.43, install);
        beacon("SL-5-03", "48:87:2D:9E:4A:80", f5.getId(), 351.5, 18.96, 18.43, install);
        beacon("SL-5-04", "48:87:2D:9E:4A:91", f5.getId(), 361.5, 19.34, 17.43, install);

        // 5. 课程
        Course c1 = course("SE101", "软件工程综合设计", teacher.getId(), new BigDecimal("3.0"));
        Course c2 = course("CN102", "计算机网络", teacher.getId(), new BigDecimal("2.5"));
        Course c3 = course("DB103", "数据库系统原理", teacher.getId(), new BigDecimal("3.0"));

        // 6. 课表：周一到周日各排三节（上午 / 下午 / 晚上），保证任意时段演示都有数据可查
        Poi[] rooms = {r401, r402, r403, r501, r502, r503};
        Course[] courses = {c1, c2, c3};
        for (int day = 1; day <= 7; day++) {
            schedule(student.getId(), courses[(day - 1) % 3].getId(), rooms[(day - 1) % 6].getId(),
                    day, LocalTime.of(8, 0), LocalTime.of(9, 40));
            schedule(student.getId(), courses[day % 3].getId(), rooms[day % 6].getId(),
                    day, LocalTime.of(14, 0), LocalTime.of(15, 40));
            schedule(student.getId(), courses[(day + 1) % 3].getId(), rooms[(day + 2) % 6].getId(),
                    day, LocalTime.of(19, 0), LocalTime.of(20, 40));
        }

        log.info("=== 演示数据导入完成：用户 3 / 楼层 2 / POI 10 / 信标 7 / 课程 3 / 课表 21 ===");
        log.info("演示账号：admin / teacher / student，密码均为 123456");
    }

    private User user(String username, String realName, int roleType) {
        User u = new User();
        u.setUsername(username);
        u.setPassword(passwordEncoder.encode("123456"));
        u.setRealName(realName);
        u.setRoleType(roleType);
        u.setCreatedAt(LocalDateTime.now());
        userMapper.insert(u);
        return u;
    }

    private Floor floor(String buildingName, int floorNum, String floorName, int w, int h) {
        Floor f = new Floor();
        f.setBuildingName(buildingName);
        f.setFloorNum(floorNum);
        f.setFloorName(floorName);
        // Addressables 地址：客户端按这个 key 异步加载楼层精细模型
        f.setMapFile("Addressables/Indoor/" + pinyinKey(buildingName) + "_" + floorNum + "F");
        f.setMapWidth(BigDecimal.valueOf(w));
        f.setMapHeight(BigDecimal.valueOf(h));
        f.setCreatedAt(LocalDateTime.now());
        floorMapper.insert(f);
        return f;
    }

    /**
     * @param xEast  东向坐标 X
     * @param yHeight 高度（台账里的 Y 轴，向上）
     * @param zNorth 北向坐标（台账里的 Z 轴）
     *               <p>入库时转成 x_pos=东、y_pos=北、z_pos=高，与设计文档的层内平面口径一致。</p>
     */
    private Poi poi(String poiName, String poiType, Long floorId,
                    double xEast, double yHeight, double zNorth, String desc) {
        Poi p = new Poi();
        p.setPoiName(poiName);
        p.setPoiType(poiType);
        p.setFloorId(floorId);
        p.setXPos(BigDecimal.valueOf(xEast));
        p.setYPos(BigDecimal.valueOf(zNorth));
        p.setZPos(BigDecimal.valueOf(yHeight));
        p.setUploaderId(adminId);
        p.setAuditStatus(Poi.AUDIT_EFFECTIVE);
        p.setDescription(desc);
        p.setCreatedAt(LocalDateTime.now());
        poiMapper.insert(p);
        return p;
    }

    private void beacon(String code, String macAddress, Long floorId,
                        double xEast, double yHeight, double zNorth, LocalDate install) {
        Beacon b = new Beacon();
        b.setCode(code);
        b.setMacAddress(macAddress);
        b.setFloorId(floorId);
        b.setXPos(BigDecimal.valueOf(xEast));
        b.setYPos(BigDecimal.valueOf(zNorth));
        b.setZPos(BigDecimal.valueOf(yHeight));
        b.setStatus(1);
        b.setInstallDate(install);
        beaconMapper.insert(b);
    }

    /** 演示用的资源目录名，真实项目里换成 Unity 侧的 Addressables 分组名即可 */
    private String pinyinKey(String buildingName) {
        return "shuangli";
    }

    private Course course(String code, String name, Long teacherId, BigDecimal credit) {
        Course c = new Course();
        c.setCode(code);
        c.setName(name);
        c.setTeacherId(teacherId);
        c.setCredit(credit);
        courseMapper.insert(c);
        return c;
    }

    private void schedule(Long userId, Long courseId, Long poiId, int weekDay,
                          LocalTime start, LocalTime end) {
        Schedule s = new Schedule();
        s.setUserId(userId);
        s.setCourseId(courseId);
        s.setPoiId(poiId);
        s.setWeekDay(weekDay);
        s.setStartTime(start);
        s.setEndTime(end);
        s.setWeekStart(1);
        s.setWeekEnd(18);
        s.setCreatedAt(LocalDateTime.now());
        scheduleMapper.insert(s);
    }
}
