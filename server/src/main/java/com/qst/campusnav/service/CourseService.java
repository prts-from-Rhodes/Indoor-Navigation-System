package com.qst.campusnav.service;

import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.CourseDTO;
import com.qst.campusnav.entity.Course;
import com.qst.campusnav.entity.User;
import com.qst.campusnav.mapper.CourseMapper;
import com.qst.campusnav.mapper.UserMapper;
import com.qst.campusnav.security.UserContext;
import com.qst.campusnav.vo.ApiVO;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Locale;
import java.util.Set;

/**
 * 课程目录服务（UC-4 管理地图 · 课程导入）。
 *
 * <p>业务规则：</p>
 * <ol>
 *   <li>BR-C1：课程代码全局唯一（uk_course_code），导入按代码 upsert，
 *       保证教务重复导入同一份 Excel 不会产生重复课程。</li>
 *   <li>BR-C2：整批一个事务。任一条数据非法（代码重复、教师不存在）整批回滚，
 *       避免「导了一半」导致课表引用到半截数据。</li>
 *   <li>BR-C3：教师可为空。教务先建课程目录、后指派教师是常态，
 *       但一旦指定就必须是库中存在的用户。</li>
 * </ol>
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class CourseService {

    private final CourseMapper courseMapper;
    private final UserMapper userMapper;

    /**
     * 批量导入课程目录，按课程代码 upsert。
     */
    @Transactional
    public ApiVO.CourseImportVO importCourses(CourseDTO req) {
        UserContext.requireAdmin();

        List<CourseDTO.Item> items = req.getCourses();
        if (items == null || items.isEmpty()) {
            throw BusinessException.badRequest("课程列表不能为空");
        }

        // BR-C1：同一批里代码不能重复，否则 upsert 顺序决定结果，语义不确定
        Set<String> seen = new HashSet<>();
        for (CourseDTO.Item item : items) {
            String code = normalizeCode(item.getCode());
            if (!seen.add(code)) {
                throw BusinessException.badRequest("本批中课程代码重复：" + code);
            }
            item.setCode(code);
        }

        // BR-C3：指定的教师必须存在
        Set<Long> teacherIds = new HashSet<>();
        for (CourseDTO.Item item : items) {
            if (item.getTeacherId() != null) {
                teacherIds.add(item.getTeacherId());
            }
        }
        if (!teacherIds.isEmpty()) {
            List<User> teachers = userMapper.selectByIds(new ArrayList<>(teacherIds));
            Set<Long> found = new HashSet<>();
            for (User u : teachers) {
                found.add(u.getId());
            }
            for (Long id : teacherIds) {
                if (!found.contains(id)) {
                    throw BusinessException.badRequest("授课教师不存在：" + id);
                }
            }
        }

        int inserted = 0;
        int updated = 0;
        List<Long> ids = new ArrayList<>(items.size());

        for (CourseDTO.Item item : items) {
            Course exist = courseMapper.selectByCode(item.getCode());
            if (exist == null) {
                Course course = new Course();
                course.setCode(item.getCode());
                course.setName(item.getName().trim());
                course.setTeacherId(item.getTeacherId());
                course.setCredit(item.getCredit());
                courseMapper.insert(course);
                ids.add(course.getId());
                inserted++;
            } else {
                exist.setName(item.getName().trim());
                exist.setTeacherId(item.getTeacherId());
                exist.setCredit(item.getCredit());
                courseMapper.updateById(exist);
                ids.add(exist.getId());
                updated++;
            }
        }

        log.info("课程导入完成 新增={} 更新={} 合计={}", inserted, updated, items.size());
        return ApiVO.CourseImportVO.builder()
                .total(items.size())
                .inserted(inserted)
                .updated(updated)
                .courseIds(ids)
                .build();
    }

    /** 课程代码统一去空格转大写，避免 "cs101" 与 "CS101" 被当成两门课 */
    private String normalizeCode(String code) {
        return code == null ? "" : code.trim().toUpperCase(Locale.ROOT);
    }
}
