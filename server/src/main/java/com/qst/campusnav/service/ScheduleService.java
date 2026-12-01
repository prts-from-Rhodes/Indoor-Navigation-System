package com.qst.campusnav.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.qst.campusnav.common.BusinessException;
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

import java.time.Duration;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.Collection;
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
            classrooms = poiMapper.selectList(new LambdaQueryWrapper<Poi>()
                    .eq(Poi::getFloorId, floorId)
                    .eq(Poi::getPoiType, "classroom")
                    .eq(Poi::getAuditStatus, Poi.AUDIT_EFFECTIVE)
                    .orderByAsc(Poi::getId));
            if (classrooms.isEmpty()) {
                throw BusinessException.notFound("该楼层下没有登记教室：" + floorId);
            }
        }

        LocalDateTime now = LocalDateTime.now();
        int weekDay = now.getDayOfWeek().getValue(); // 1 周一 … 7 周日
        List<Long> poiIds = classrooms.stream().map(Poi::getId).toList();

        // 一次性取出这些教室当天的排课，避免 N+1
        List<Schedule> todaySchedules = scheduleMapper.selectList(new LambdaQueryWrapper<Schedule>()
                .in(Schedule::getPoiId, poiIds)
                .eq(Schedule::getWeekDay, weekDay));

        Map<Long, List<Schedule>> byPoi = todaySchedules.stream()
                .collect(Collectors.groupingBy(Schedule::getPoiId));

        Map<Long, Course> courseMap = loadCourses(todaySchedules);
        Map<Long, User> teacherMap = loadTeachers(courseMap.values());

        // 设计文档 C3：课程记录缺失时标为「未知」，不默认空闲。
        // 判定口径：该教室在整张课表里从未出现过任何排课，视为元数据缺失；
        // 有排课但今天没课，才是真正的「空闲」。
        List<Schedule> everScheduled = scheduleMapper.selectList(new LambdaQueryWrapper<Schedule>()
                .in(Schedule::getPoiId, poiIds)
                .select(Schedule::getPoiId));
        Set<Long> scheduledPoiIds = everScheduled.stream()
                .map(Schedule::getPoiId)
                .collect(Collectors.toSet());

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
        User teacher = course == null ? null : teacherMap.get(course.getTeacherId());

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
            User teacher = course == null ? null : teacherMap.get(course.getTeacherId());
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

    private Map<Long, Course> loadCourses(Collection<Schedule> schedules) {
        if (schedules.isEmpty()) {
            return Map.of();
        }
        List<Long> ids = schedules.stream().map(Schedule::getCourseId).distinct().toList();
        return courseMapper.selectByIds(ids).stream()
                .collect(Collectors.toMap(Course::getId, Function.identity(), (a, b) -> a));
    }

    private Map<Long, User> loadTeachers(Collection<Course> courses) {
        List<Long> ids = courses.stream()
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
