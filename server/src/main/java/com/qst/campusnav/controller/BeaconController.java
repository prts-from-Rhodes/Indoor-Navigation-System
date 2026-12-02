package com.qst.campusnav.controller;

import com.qst.campusnav.common.Result;
import com.qst.campusnav.dto.BeaconDTO;
import com.qst.campusnav.service.BeaconService;
import com.qst.campusnav.vo.ApiVO;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import java.util.List;

/**
 * 信标台账接口（UC-4 管理地图 · 信标台账维护）。
 * <p>写操作全部要求管理员身份，非管理员调用返回 403；查询对登录用户开放，
 * 但只有管理员能看到已停用的信标。</p>
 */
@RestController
@RequestMapping("/beacon")
@RequiredArgsConstructor
public class BeaconController {

    private final BeaconService beaconService;

    /**
     * 查询信标台账，默认只返回在网信标。
     * 管理端可传 includeDisabled=true 查看含停用项的全量台账（非管理员传了也无效）。
     */
    @GetMapping("/list")
    public Result<List<ApiVO.BeaconVO>> list(@RequestParam(required = false) Long floorId,
                                             @RequestParam(required = false) Boolean includeDisabled) {
        return Result.ok(beaconService.list(floorId, includeDisabled));
    }

    /** 管理员录入或维护信标（id 为空新增，非空修改） */
    @PostMapping("/maintain")
    public Result<ApiVO.BeaconVO> maintain(@Valid @RequestBody BeaconDTO dto) {
        return Result.ok("保存成功", beaconService.maintain(dto));
    }

    /**
     * 管理员停用信标。
     * <p>与 POI 同口径：不物理删除，只把 status 置为 0 —— 停用即退出定位解算，
     * 但现场台账与历史定位依据仍可追溯。</p>
     */
    @DeleteMapping("/{id}")
    public Result<Void> disable(@PathVariable Long id) {
        beaconService.disable(id);
        return Result.ok("已停用", null);
    }
}
