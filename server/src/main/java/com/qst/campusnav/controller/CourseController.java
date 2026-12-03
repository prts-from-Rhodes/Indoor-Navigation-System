package com.qst.campusnav.controller;

import com.qst.campusnav.common.Result;
import com.qst.campusnav.dto.CourseDTO;
import com.qst.campusnav.service.CourseService;
import com.qst.campusnav.vo.ApiVO;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/**
 * 课程目录接口（UC-4 管理地图 · 课程导入）。
 */
@RestController
@RequestMapping("/course")
@RequiredArgsConstructor
public class CourseController {

    private final CourseService courseService;

    /**
     * 管理员批量导入课程目录。按课程代码 upsert，整批事务。
     */
    @PostMapping("/import")
    public Result<ApiVO.CourseImportVO> importCourses(@Valid @RequestBody CourseDTO req) {
        return Result.ok("导入完成", courseService.importCourses(req));
    }
}
