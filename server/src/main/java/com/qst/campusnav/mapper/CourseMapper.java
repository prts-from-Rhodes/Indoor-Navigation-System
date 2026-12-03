package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.qst.campusnav.entity.Course;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;

import java.util.Collection;
import java.util.List;

/**
 * 课程数据访问。
 *
 * <p>SQL 写在 {@code resources/mapper/CourseMapper.xml}，接口只留方法签名。</p>
 */
@Mapper
public interface CourseMapper extends BaseMapper<Course> {

    /**
     * 按 id 集合批量取课程，供课表/教室状态一次性装配课程与教师信息，避免逐条回查。
     */
    List<Course> selectCoursesByIds(@Param("ids") Collection<Long> ids);

    /**
     * 按课程代码查（uk_course_code 唯一），课程导入时作为 upsert 的匹配键。
     */
    Course selectByCode(@Param("code") String code);
}
