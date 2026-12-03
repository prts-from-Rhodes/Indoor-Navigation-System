package com.qst.campusnav.controller;

import com.qst.campusnav.common.Result;
import com.qst.campusnav.dto.ScheduleDTO;
import com.qst.campusnav.service.ScheduleService;
import com.qst.campusnav.vo.ApiVO;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import java.util.List;

/**
 * 课表与教室状态接口（UC-5）。
 */
@RestController
@RequestMapping("/schedule")
@RequiredArgsConstructor
public class ScheduleController {

    private final ScheduleService scheduleService;

    /** 返回当前登录用户的个人课表 */
    @GetMapping("/list")
    public Result<List<ApiVO.ScheduleVO>> list() {
        return Result.ok(scheduleService.list());
    }

    /**
     * 返回教室实时占用状态。
     * poiId 与 floorId 至少传一个；传 floorId 时返回该楼层全部教室。
     */
    @GetMapping("/classroom-status")
    public Result<List<ApiVO.ClassroomStatusVO>> classroomStatus(
            @RequestParam(required = false) Long poiId,
            @RequestParam(required = false) Long floorId) {
        return Result.ok(scheduleService.classroomStatus(poiId, floorId));
    }

    /**
     * 管理员维护排课记录。教室状态由排课实时推导，因此这是「教室状态维护」的写入口。
     */
    @PostMapping("/maintain")
    public Result<ApiVO.ScheduleVO> maintain(@Valid @RequestBody ScheduleDTO dto) {
        return Result.ok("保存成功", scheduleService.maintain(dto));
    }
}
