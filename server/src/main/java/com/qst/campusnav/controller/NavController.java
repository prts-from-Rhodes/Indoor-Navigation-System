package com.qst.campusnav.controller;

import com.qst.campusnav.common.Result;
import com.qst.campusnav.dto.NavDTO;
import com.qst.campusnav.service.NavService;
import com.qst.campusnav.vo.ApiVO;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/**
 * 导航接口：发起 / 上报信号 / 拉取位置 / 完成 / 中断 / 历史记录。
 */
@RestController
@RequestMapping("/nav")
@RequiredArgsConstructor
public class NavController {

    private final NavService navService;

    /** 发起导航，创建进行中记录 */
    @PostMapping("/start")
    public Result<ApiVO.NavStartVO> start(@Valid @RequestBody NavDTO.StartReq req) {
        return Result.ok("导航已发起", navService.start(req));
    }

    /** 上报 BLE 信号，服务端三边定位解算 */
    @PostMapping("/beacon")
    public Result<ApiVO.LocationVO> reportBeacon(@Valid @RequestBody NavDTO.BeaconReportReq req) {
        return Result.ok("解算成功", navService.reportBeacon(req));
    }

    /** 拉取最近解算坐标 */
    @GetMapping("/location")
    public Result<ApiVO.LocationVO> location(@RequestParam Long navId) {
        return Result.ok(navService.location(navId));
    }

    /** 正常结束导航：终态迁移并保存轨迹与里程 */
    @PostMapping("/finish")
    public Result<ApiVO.NavHistoryVO> finish(@Valid @RequestBody NavDTO.FinishReq req) {
        return Result.ok("导航已完成", navService.finish(req));
    }

    /** 中断导航：不保存轨迹与里程 */
    @PostMapping("/abort")
    public Result<ApiVO.NavHistoryVO> abort(@Valid @RequestBody NavDTO.AbortReq req) {
        return Result.ok("导航已中断", navService.abort(req));
    }

    /** 历史记录分页（多级联查：用户 → 记录 → 轨迹点），默认每页 20 条 */
    @GetMapping("/history")
    public Result<ApiVO.PageVO<ApiVO.NavHistoryVO>> history(
            @RequestParam(defaultValue = "1") long page,
            @RequestParam(defaultValue = "20") long size,
            @RequestParam(required = false) Boolean withTrack) {
        return Result.ok(navService.history(page, size, withTrack));
    }

    /** 单条记录详情（含完整轨迹） */
    @GetMapping("/{id}")
    public Result<ApiVO.NavHistoryVO> detail(@PathVariable Long id) {
        return Result.ok(navService.detail(id));
    }
}
