package com.qst.campusnav.controller;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.qst.campusnav.common.Result;
import com.qst.campusnav.entity.Floor;
import com.qst.campusnav.mapper.FloorMapper;
import com.qst.campusnav.vo.ApiVO;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.GetMapping;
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

    private final FloorMapper floorMapper;

    /**
     * 楼层列表，可按楼栋过滤。
     *
     * @param building 楼栋名称，不传返回全部
     */
    @GetMapping("/list")
    public Result<List<ApiVO.FloorVO>> list(@RequestParam(required = false) String building) {
        List<Floor> floors = floorMapper.selectList(new LambdaQueryWrapper<Floor>()
                .eq(building != null && !building.isBlank(), Floor::getBuildingName, building)
                .orderByAsc(Floor::getBuildingName)
                .orderByAsc(Floor::getFloorNum));

        List<ApiVO.FloorVO> data = floors.stream()
                .map(f -> ApiVO.FloorVO.builder()
                        .id(f.getId())
                        .buildingName(f.getBuildingName())
                        .floorNum(f.getFloorNum())
                        .floorName(f.getFloorName())
                        .mapFile(f.getMapFile())
                        .mapWidth(f.getMapWidth())
                        .mapHeight(f.getMapHeight())
                        .build())
                .toList();
        return Result.ok(data);
    }
}
