package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.qst.campusnav.entity.Course;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;

import java.util.Collection;
import java.util.List;

/**
 * 课程数据访问。
 */
@Mapper
public interface CourseMapper extends BaseMapper<Course> {

    /**
     * 按 id 集合批量取课程，供课表/教室状态一次性装配课程与教师信息，避免逐条回查。
     */
    @Select("""
            <script>
            SELECT * FROM t_course
             WHERE id IN
             <foreach collection='ids' item='id' open='(' separator=',' close=')'>#{id}</foreach>
            </script>
            """)
    List<Course> selectCoursesByIds(@Param("ids") Collection<Long> ids);

    /**
     * 按课程代码查（uk_course_code 唯一），课程导入时作为 upsert 的匹配键。
     */
    @Select("SELECT * FROM t_course WHERE code = #{code}")
    Course selectByCode(@Param("code") String code);
}
