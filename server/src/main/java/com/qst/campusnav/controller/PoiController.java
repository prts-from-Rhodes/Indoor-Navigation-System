package com.qst.campusnav.controller;

import com.qst.campusnav.common.Result;
import com.qst.campusnav.dto.PoiDTO;
import com.qst.campusnav.service.PoiService;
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
 * POI 接口：查询与维护。
 */
@RestController
@RequestMapping("/poi")
@RequiredArgsConstructor
public class PoiController {

    private final PoiService poiService;

    /** 返回已录入生效的 POI，可按楼层 / 分类过滤 */
    @GetMapping("/list")
    public Result<List<ApiVO.PoiVO>> list(@RequestParam(required = false) Long floorId,
                                          @RequestParam(required = false) String category) {
        return Result.ok(poiService.list(floorId, category));
    }

    /** 管理员录入或维护 POI（id 为空新增，非空修改） */
    @PostMapping("/maintain")
    public Result<ApiVO.PoiVO> maintain(@Valid @RequestBody PoiDTO dto) {
        return Result.ok("保存成功", poiService.maintain(dto));
    }

    /** 管理员删除 POI */
    @DeleteMapping("/{id}")
    public Result<Void> delete(@PathVariable Long id) {
        poiService.delete(id);
        return Result.ok("删除成功", null);
    }
}
