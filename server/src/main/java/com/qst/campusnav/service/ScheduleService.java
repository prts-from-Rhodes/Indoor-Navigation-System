package com.qst.campusnav.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.ScheduleDTO;
import com.qst.campusnav.entity.Course;
import com.qst.campusnav.entity.Floor;
import com.qst.campusnav.entity.Poi;
import com.qst.campusnav.entity.Schedule;
import com.qst.campusnav.entity.User;
import com.qst.campusnav.mapper.CourseMapper;
import com.qst.campusnav.mapper.FloorMapper;
import com.qst.campusnav.mapper.PoiMapper;
import com.qst.campusnav.mapper.ScheduleMapper;
import com.qst.campusnav.mapper.UserMapper;
import com.qst.campusnav.security.UserContext;
import com.qst.campusnav.vo.ApiVO;
import lombok.RequiredArgsConstructor;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.time.Duration;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.Collection;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.function.Function;
import java.util.stream.Collectors;

/**
 * 课表联动服务（UC-5）。
 * <p>核心能力：返回个人课表；依据服务端时间与排课数据判定教室「上课 / 空闲」。</p>
 */
@Service
@RequiredArgsConstructor
public class ScheduleService {

    private static final DateTimeFormatter HH_MM = DateTimeFormatter.ofPattern("HH:mm");

    private final ScheduleMapper scheduleMapper;
    private final CourseMapper courseMapper;
    private final PoiMapper poiMapper;
    private final FloorMapper floorMapper;
    private final UserMapper userMapper;

    /**
     * 管理员维护排课记录（UC-4 管理地图 · 教室状态维护）。id 为空 → 新增；非空 → 修改。
     *
     * <p>「教室状态」是由排课实时推导的派生量，没有一个 status 字段可以改，
     * 因此维护教室可用状态的唯一入口就是维护排课。这里把两类冲突在写入前拦掉：</p>
     * <ol>
     *   <li>同一学生在同一时段被排了两门课；</li>
     *   <li>同一教室在同一时段被两门课占用。</li>
     * </ol>
     */
    @Transactional
    public ApiVO.ScheduleVO maintain(ScheduleDTO dto) {
        UserContext.requireAdmin();

        if (!dto.getEndTime().isAfter(dto.getStartTime())) {
            throw BusinessException.badRequest("结束时间必须晚于开始时间");
        }

        int weekStart = dto.getWeekStart() == null ? 1 : dto.getWeekStart();
        int weekEnd = dto.getWeekEnd() == null ? 18 : dto.getWeekEnd();
        if (weekEnd < weekStart) {
            throw BusinessException.badRequest("结束教学周不能小于起始教学周");
        }

        // 关联对象必须存在，否则外键报错只能给用户一句 500
        if (userMapper.selectById(dto.getUserId()) == null) {
            throw BusinessException.notFound("课表所属用户不存在：" + dto.getUserId());
        }
        if (courseMapper.selectById(dto.getCourseId()) == null) {
            throw BusinessException.notFound("课程不存在：" + dto.getCourseId());
        }
        Poi poi = poiMapper.selectById(dto.getPoiId());
        if (poi == null) {
            throw BusinessException.notFound("教室不存在：" + dto.getPoiId());
        }
        if (!"classroom".equals(poi.getPoiType())) {
            throw BusinessException.badRequest("该 POI 不是教室（poi_type 需为 classroom）：" + poi.getPoiName());
        }
        if (!Integer.valueOf(Poi.AUDIT_EFFECTIVE).equals(poi.getAuditStatus())) {
            throw BusinessException.badRequest("该教室已停用，不能排课：" + poi.getPoiName());
        }

        if (scheduleMapper.countUserConflict(dto.getUserId(), dto.getWeekDay(),
                dto.getStartTime(), dto.getEndTime(), weekStart, weekEnd, dto.getId()) > 0) {
            throw BusinessException.conflict("该学生在此时间段已有课程，请先调整已有排课");
        }
        if (scheduleMapper.countClassroomConflict(dto.getPoiId(), dto.getWeekDay(),
                dto.getStartTime(), dto.getEndTime(), weekStart, weekEnd, dto.getId()) > 0) {
            throw BusinessException.conflict("该教室在此时间段已被占用：" + poi.getPoiName());
        }

        Schedule schedule;
        if (dto.getId() == null) {
            schedule = new Schedule();
        } else {
            schedule = scheduleMapper.selectById(dto.getId());
            if (schedule == null) {
                throw BusinessException.notFound("排课记录不存在：" + dto.getId());
            }
        }
        schedule.setUserId(dto.getUserId());
        schedule.setCourseId(dto.getCourseId());
        schedule.setPoiId(dto.getPoiId());
        schedule.setWeekDay(dto.getWeekDay());
        schedule.setStartTime(dto.getStartTime());
        schedule.setEndTime(dto.getEndTime());
        schedule.setWeekStart(weekStart);
        schedule.setWeekEnd(weekEnd);

        if (dto.getId() == null) {
            scheduleMapper.insert(schedule);
        } else {
            scheduleMapper.updateById(schedule);
        }
        return toScheduleVO(List.of(schedule)).get(0);
    }

    /**
     * 当前用户的个人课表，按星期与开始时间排序。
     */
    public List<ApiVO.ScheduleVO> list() {
        Long userId = UserContext.userId();
        List<Schedule> schedules = scheduleMapper.selectList(new LambdaQueryWrapper<Schedule>()
                .eq(Schedule::getUserId, userId)
                .orderByAsc(Schedule::getWeekDay)
                .orderByAsc(Schedule::getStartTime));

        return toScheduleVO(schedules);
    }

    /**
     * 教室实时状态。poiId 与 floorId 至少传一个；传 floorId 时返回该楼层下全部教室。
     */
    public List<ApiVO.ClassroomStatusVO> classroomStatus(Long poiId, Long floorId) {
        if (poiId == null && floorId == null) {
            throw BusinessException.badRequest("poiId 与 floorId 至少传一个");
        }

        List<Poi> classrooms;
        if (poiId != null) {
            Poi poi = poiMapper.selectById(poiId);
            if (poi == null) {
                throw BusinessException.notFound("POI 不存在：" + poiId);
            }
            classrooms = List.of(poi);
        } else {
            // 只把分类为 classroom 的 POI 视为教室
            classrooms = poiMapper.selectEffectiveByFloorAndType(floorId, "classroom");
            if (classrooms.isEmpty()) {
                throw BusinessException.notFound("该楼层下没有登记教室：" + floorId);
            }
        }

        LocalDateTime now = LocalDateTime.now();
        int weekDay = now.getDayOfWeek().getValue(); // 1 周一 … 7 周日
        List<Long> poiIds = classrooms.stream().map(Poi::getId).toList();

        // 一次性取出这些教室当天的排课，避免 N+1
        List<Schedule> todaySchedules = scheduleMapper.selectByPoiIdsAndWeekDay(poiIds, weekDay);

        Map<Long, List<Schedule>> byPoi = todaySchedules.stream()
                .collect(Collectors.groupingBy(Schedule::getPoiId));

        Map<Long, Course> courseMap = loadCourses(todaySchedules);
        Map<Long, User> teacherMap = loadTeachers(courseMap.values());

        // 设计文档 C3：课程记录缺失时标为「未知」，不默认空闲。
        // 判定口径：该教室在整张课表里从未出现过任何排课，视为元数据缺失；
        // 有排课但今天没课，才是真正的「空闲」。
        Set<Long> scheduledPoiIds = new HashSet<>(scheduleMapper.selectScheduledPoiIds(poiIds));

        List<ApiVO.ClassroomStatusVO> result = new ArrayList<>(classrooms.size());
        for (Poi poi : classrooms) {
            result.add(judge(poi, byPoi.getOrDefault(poi.getId(), List.of()), courseMap, teacherMap,
                    now, scheduledPoiIds.contains(poi.getId())));
        }
        return result;
    }

    /**
     * 判定单个教室状态：当前时段有课 → busy；无课但有排课记录 → idle 并给出最近一节课倒计时；
     * 从未排过课 → unknown（课程记录缺失，不臆断为空闲）。
     */
    private ApiVO.ClassroomStatusVO judge(Poi poi, List<Schedule> schedules,
                                          Map<Long, Course> courseMap, Map<Long, User> teacherMap,
                                          LocalDateTime now, boolean everScheduled) {
        if (!everScheduled) {
            return ApiVO.ClassroomStatusVO.builder()
                    .poiId(poi.getId())
                    .classroomName(poi.getPoiName())
                    .status("unknown")
                    .statusText("未知")
                    .minutesToStart(null)
                    .build();
        }

        LocalTime nowTime = now.toLocalTime();

        Schedule ongoing = null;
        Schedule upcoming = null;
        long minMinutes = Long.MAX_VALUE;

        for (Schedule s : schedules) {
            if (!nowTime.isBefore(s.getStartTime()) && !nowTime.isAfter(s.getEndTime())) {
                ongoing = s;
                break;
            }
            if (nowTime.isBefore(s.getStartTime())) {
                long minutes = Duration.between(nowTime, s.getStartTime()).toMinutes();
                if (minutes < minMinutes) {
                    minMinutes = minutes;
                    upcoming = s;
                }
            }
        }

        Schedule hit = ongoing != null ? ongoing : upcoming;
        Course course = hit == null ? null : courseMap.get(hit.getCourseId());
        User teacher = teacherOf(course, teacherMap);

        String timeRange = hit == null ? null
                : hit.getStartTime().format(HH_MM) + "-" + hit.getEndTime().format(HH_MM);

        if (ongoing != null) {
            return ApiVO.ClassroomStatusVO.builder()
                    .poiId(poi.getId())
                    .classroomName(poi.getPoiName())
                    .status("busy")
                    .statusText("上课中")
                    .courseName(course == null ? null : course.getName())
                    .teacherName(teacher == null ? null : teacher.getRealName())
                    .timeRange(timeRange)
                    .minutesToStart(0L)
                    .build();
        }

        return ApiVO.ClassroomStatusVO.builder()
                .poiId(poi.getId())
                .classroomName(poi.getPoiName())
                .status("idle")
                .statusText("空闲")
                .courseName(course == null ? null : course.getName())
                .teacherName(teacher == null ? null : teacher.getRealName())
                .timeRange(timeRange)
                .minutesToStart(upcoming == null ? null : minMinutes)
                .build();
    }

    private List<ApiVO.ScheduleVO> toScheduleVO(List<Schedule> schedules) {
        if (schedules.isEmpty()) {
            return new ArrayList<>();
        }
        Map<Long, Course> courseMap = loadCourses(schedules);
        Map<Long, User> teacherMap = loadTeachers(courseMap.values());

        List<Long> poiIds = schedules.stream().map(Schedule::getPoiId).distinct().toList();
        Map<Long, Poi> poiMap = poiMapper.selectByIds(poiIds).stream()
                .collect(Collectors.toMap(Poi::getId, Function.identity(), (a, b) -> a));
        List<Long> floorIds = poiMap.values().stream().map(Poi::getFloorId).distinct().toList();
        Map<Long, Floor> floorMap = floorIds.isEmpty() ? Map.of()
                : floorMapper.selectByIds(floorIds).stream()
                .collect(Collectors.toMap(Floor::getId, Function.identity(), (a, b) -> a));

        List<ApiVO.ScheduleVO> result = new ArrayList<>(schedules.size());
        for (Schedule s : schedules) {
            Course course = courseMap.get(s.getCourseId());
            User teacher = teacherOf(course, teacherMap);
            Poi poi = poiMap.get(s.getPoiId());
            Floor floor = poi == null ? null : floorMap.get(poi.getFloorId());

            result.add(ApiVO.ScheduleVO.builder()
                    .id(s.getId())
                    .courseCode(course == null ? null : course.getCode())
                    .courseName(course == null ? null : course.getName())
                    .teacherName(teacher == null ? null : teacher.getRealName())
                    .weekDay(s.getWeekDay())
                    .startTime(s.getStartTime().format(HH_MM))
                    .endTime(s.getEndTime().format(HH_MM))
                    .weekStart(s.getWeekStart())
                    .weekEnd(s.getWeekEnd())
                    .poiId(s.getPoiId())
                    .classroomName(poi == null ? null : poi.getPoiName())
                    .building(floor == null ? null : floor.getBuildingName())
                    .floorNo(floor == null ? null : floor.getFloorNum())
                    .build());
        }
        return result;
    }

    /**
     * 取课程对应的教师。
     * <p>注意 {@code Map.of()} 这类不可变 Map 对 {@code get(null)} 会直接抛 NPE，
     * 而 {@code course.teacher_id} 本来就可空（课程目录先建、教师后指派），
     * 所以这里必须先判空再查表。</p>
     */
    private User teacherOf(Course course, Map<Long, User> teacherMap) {
        if (course == null || course.getTeacherId() == null) {
            return null;
        }
        return teacherMap.get(course.getTeacherId());
    }

    private Map<Long, Course> loadCourses(Collection<Schedule> schedules) {
        if (schedules.isEmpty()) {
            return Map.of();
        }
        List<Long> ids = schedules.stream().map(Schedule::getCourseId).distinct().toList();
        return courseMapper.selectCoursesByIds(ids).stream()
                .collect(Collectors.toMap(Course::getId, Function.identity(), (a, b) -> a));
    }

    private Map<Long, User> loadTeachers(Collection<Course> courses) {        List<Long> ids = courses.stream()
                .map(Course::getTeacherId)
                .filter(java.util.Objects::nonNull)
                .distinct()
                .toList();
        if (ids.isEmpty()) {
            return Map.of();
        }
        return userMapper.selectByIds(ids).stream()
                .collect(Collectors.toMap(User::getId, Function.identity(), (a, b) -> a));
    }

    /**
     * 预留：按教学周过滤（当前实现不校验周次，后续接入学期起始日期后启用）。
     */
    protected boolean inCurrentWeek(Schedule s, LocalDate today) {
        return true;
    }
}
