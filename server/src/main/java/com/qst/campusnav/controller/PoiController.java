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

    /**
     * 查询 POI。默认只返回「已生效」数据。
     * 管理端可传 includeDisabled=true 查看含停用项的全量数据（非管理员传了也无效）。
     */
    @GetMapping("/list")
    public Result<List<ApiVO.PoiVO>> list(@RequestParam(required = false) Long floorId,
                                          @RequestParam(required = false) String category,
                                          @RequestParam(required = false) Boolean includeDisabled) {
        return Result.ok(poiService.list(floorId, category, includeDisabled));
    }

    /** 管理员录入或维护 POI（id 为空新增，非空修改） */
    @PostMapping("/maintain")
    public Result<ApiVO.PoiVO> maintain(@Valid @RequestBody PoiDTO dto) {
        return Result.ok("保存成功", poiService.maintain(dto));
    }

    /**
     * 管理员停用 POI。
     * <p>设计文档 B4 要求「不提供删除操作，以停用代替物理删除」，因此这里只把
     * audit_status 置为 0，数据仍保留，历史导航记录不受影响。</p>
     */
    @DeleteMapping("/{id}")
    public Result<Void> disable(@PathVariable Long id) {
        poiService.disable(id);
        return Result.ok("已停用", null);
    }
}
