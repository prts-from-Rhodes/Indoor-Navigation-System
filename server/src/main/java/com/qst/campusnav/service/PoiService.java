package com.qst.campusnav.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.PoiDTO;
import com.qst.campusnav.entity.Floor;
import com.qst.campusnav.entity.NavRecord;
import com.qst.campusnav.entity.Poi;
import com.qst.campusnav.mapper.FloorMapper;
import com.qst.campusnav.mapper.NavRecordMapper;
import com.qst.campusnav.mapper.PoiMapper;
import com.qst.campusnav.security.UserContext;
import com.qst.campusnav.vo.ApiVO;
import lombok.RequiredArgsConstructor;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.util.StringUtils;

import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.function.Function;
import java.util.stream.Collectors;

/**
 * POI 管理与查询服务（UC-4 管理地图的一部分）。
 */
@Service
@RequiredArgsConstructor
public class PoiService {

    private final PoiMapper poiMapper;
    private final FloorMapper floorMapper;
    private final NavRecordMapper navRecordMapper;

    /**
     * 查询 POI 列表，可按楼层、分类过滤。供客户端渲染与管理端核对。
     */
    public List<ApiVO.PoiVO> list(Long floorId, String category) {
        LambdaQueryWrapper<Poi> wrapper = new LambdaQueryWrapper<Poi>()
                .eq(floorId != null, Poi::getFloorId, floorId)
                .eq(StringUtils.hasText(category), Poi::getCategory, category)
                .orderByAsc(Poi::getFloorId)
                .orderByAsc(Poi::getId);

        List<Poi> pois = poiMapper.selectList(wrapper);
        return toVOList(pois);
    }

    /**
     * 管理员录入或维护 POI。id 为空 → 新增；非空 → 修改。
     */
    @Transactional
    public ApiVO.PoiVO maintain(PoiDTO dto) {
        UserContext.requireAdmin();

        Floor floor = floorMapper.selectById(dto.getFloorId());
        if (floor == null) {
            throw BusinessException.notFound("楼层不存在：" + dto.getFloorId());
        }

        // 同楼层内名称不允许重复
        LambdaQueryWrapper<Poi> dupWrapper = new LambdaQueryWrapper<Poi>()
                .eq(Poi::getFloorId, dto.getFloorId())
                .eq(Poi::getName, dto.getName());
        if (dto.getId() != null) {
            dupWrapper.ne(Poi::getId, dto.getId());
        }
        Long dup = poiMapper.selectCount(dupWrapper);
        if (dup != null && dup > 0) {
            throw BusinessException.conflict("该楼层下已存在同名 POI：" + dto.getName());
        }

        Poi poi;
        if (dto.getId() == null) {
            poi = new Poi();
        } else {
            poi = poiMapper.selectById(dto.getId());
            if (poi == null) {
                throw BusinessException.notFound("POI 不存在：" + dto.getId());
            }
        }

        poi.setName(dto.getName());
        poi.setCategory(dto.getCategory());
        poi.setFloorId(dto.getFloorId());
        poi.setX(dto.getX());
        poi.setY(dto.getY());
        poi.setZ(dto.getZ());
        poi.setDescription(dto.getDescription());

        if (dto.getId() == null) {
            poiMapper.insert(poi);
        } else {
            poiMapper.updateById(poi);
        }

        return toVO(poi, floor);
    }

    /**
     * 管理员删除 POI。被导航记录引用时拒绝（外键为 RESTRICT）。
     */
    @Transactional
    public void delete(Long id) {
        UserContext.requireAdmin();
        Poi poi = poiMapper.selectById(id);
        if (poi == null) {
            throw BusinessException.notFound("POI 不存在：" + id);
        }
        Long refs = navRecordMapper.selectCount(new LambdaQueryWrapper<NavRecord>()
                .and(w -> w.eq(NavRecord::getStartPoiId, id).or().eq(NavRecord::getEndPoiId, id)));
        if (refs != null && refs > 0) {
            throw BusinessException.conflict("该 POI 已被 " + refs + " 条导航记录引用，不能删除");
        }
        poiMapper.deleteById(id);
    }

    private List<ApiVO.PoiVO> toVOList(List<Poi> pois) {
        if (pois.isEmpty()) {
            return new ArrayList<>();
        }
        List<Long> floorIds = pois.stream().map(Poi::getFloorId).distinct().toList();
        Map<Long, Floor> floorMap = floorMapper.selectByIds(floorIds).stream()
                .collect(Collectors.toMap(Floor::getId, Function.identity(), (a, b) -> a));

        List<ApiVO.PoiVO> result = new ArrayList<>(pois.size());
        for (Poi p : pois) {
            result.add(toVO(p, floorMap.get(p.getFloorId())));
        }
        return result;
    }

    private ApiVO.PoiVO toVO(Poi p, Floor floor) {
        return ApiVO.PoiVO.builder()
                .id(p.getId())
                .name(p.getName())
                .category(p.getCategory())
                .floorId(p.getFloorId())
                .building(floor == null ? null : floor.getBuilding())
                .floorNo(floor == null ? null : floor.getFloorNo())
                .x(p.getX())
                .y(p.getY())
                .z(p.getZ())
                .description(p.getDescription())
                .build();
    }
}
