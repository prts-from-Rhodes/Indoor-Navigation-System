package com.qst.campusnav.controller;

import com.qst.campusnav.common.Result;
import com.qst.campusnav.dto.FloorDTO;
import com.qst.campusnav.service.FloorService;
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
 * 楼层接口（UC-4 地图数据）。
 * <p>客户端进入建筑时，需要先拿到楼栋下的楼层列表与各层的模型资源地址（map_file），
 * 再按 Addressables 异步加载对应楼层的精细模型。</p>
 */
@RestController
@RequestMapping("/floor")
@RequiredArgsConstructor
public class FloorController {

    private final FloorService floorService;

    /**
     * 楼层列表，可按楼栋过滤。
     *
     * @param building 楼栋名称，不传返回全部
     */
    @GetMapping("/list")
    public Result<List<ApiVO.FloorVO>> list(@RequestParam(required = false) String building) {
        return Result.ok(floorService.list(building));
    }

    /** 管理员录入或维护楼层（含地图资源路径；id 为空新增，非空修改） */
    @PostMapping("/maintain")
    public Result<ApiVO.FloorVO> maintain(@Valid @RequestBody FloorDTO dto) {
        return Result.ok("保存成功", floorService.maintain(dto));
    }
}
