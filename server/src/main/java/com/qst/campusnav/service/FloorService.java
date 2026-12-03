package com.qst.campusnav.service;

import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.FloorDTO;
import com.qst.campusnav.entity.Floor;
import com.qst.campusnav.mapper.FloorMapper;
import com.qst.campusnav.security.UserContext;
import com.qst.campusnav.vo.ApiVO;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.List;

/**
 * 楼层与地图资源服务（UC-4 管理地图 · 楼层维护）。
 *
 * <p>业务规则：</p>
 * <ol>
 *   <li>BR-F1：(building_name, floor_num) 全局唯一，对应建表时的 uk_building_floor。
 *       同一栋楼同一个楼层号只能有一条记录，否则客户端楼层列表会出现两个「四楼」。</li>
 *   <li>BR-F2：楼层一旦被 POI 或信标引用就不能物理删除（外键 RESTRICT），
 *       因此本服务只提供 upsert，不提供删除。</li>
 *   <li>BR-F3：mapFile 允许为空。先建档、后补模型是现场常态，
 *       客户端遇到空 mapFile 应提示「该楼层地图未就绪」而不是白屏。</li>
 * </ol>
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class FloorService {

    private final FloorMapper floorMapper;

    /**
     * 楼层列表，可按楼栋过滤。排序固定为「楼栋 → 楼层号」，保证客户端下拉顺序稳定。
     */
    public List<ApiVO.FloorVO> list(String building) {
        return toVOList(floorMapper.selectByBuilding(building));
    }

    /**
     * 管理员录入或维护楼层。id 为空 → 新增；非空 → 修改。
     */
    @Transactional
    public ApiVO.FloorVO maintain(FloorDTO dto) {
        UserContext.requireAdmin();

        String building = dto.getBuildingName().trim();
        String floorName = dto.getFloorName().trim();

        // BR-F1：同楼同层号必须唯一
        if (floorMapper.countByBuildingAndFloor(building, dto.getFloorNum(), dto.getId()) > 0) {
            throw BusinessException.conflict(
                    String.format("楼层已存在：%s %s 层", building, dto.getFloorNum()));
        }

        Floor floor;
        if (dto.getId() == null) {
            floor = new Floor();
        } else {
            floor = floorMapper.selectById(dto.getId());
            if (floor == null) {
                throw BusinessException.notFound("楼层不存在：" + dto.getId());
            }
        }

        floor.setBuildingName(building);
        floor.setFloorNum(dto.getFloorNum());
        floor.setFloorName(floorName);
        floor.setMapFile(dto.getMapFile() == null || dto.getMapFile().isBlank()
                ? null : dto.getMapFile().trim());
        floor.setMapWidth(dto.getMapWidth() == null ? BigDecimal.ZERO : dto.getMapWidth());
        floor.setMapHeight(dto.getMapHeight() == null ? BigDecimal.ZERO : dto.getMapHeight());

        if (dto.getId() == null) {
            floorMapper.insert(floor);
        } else {
            floorMapper.updateById(floor);
        }
        log.info("楼层已保存 id={} {}{}层 mapFile={}",
                floor.getId(), floor.getBuildingName(), floor.getFloorNum(), floor.getMapFile());
        return toVO(floor);
    }

    private List<ApiVO.FloorVO> toVOList(List<Floor> floors) {
        List<ApiVO.FloorVO> result = new ArrayList<>(floors.size());
        for (Floor f : floors) {
            result.add(toVO(f));
        }
        return result;
    }

    private ApiVO.FloorVO toVO(Floor f) {
        return ApiVO.FloorVO.builder()
                .id(f.getId())
                .buildingName(f.getBuildingName())
                .floorNum(f.getFloorNum())
                .floorName(f.getFloorName())
                .mapFile(f.getMapFile())
                .mapWidth(f.getMapWidth())
                .mapHeight(f.getMapHeight())
                .build();
    }
}
