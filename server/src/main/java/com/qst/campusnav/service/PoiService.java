package com.qst.campusnav.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.PoiDTO;
import com.qst.campusnav.entity.Floor;
import com.qst.campusnav.entity.Poi;
import com.qst.campusnav.mapper.FloorMapper;
import com.qst.campusnav.mapper.PoiMapper;
import com.qst.campusnav.security.UserContext;
import com.qst.campusnav.vo.ApiVO;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.util.StringUtils;

import java.math.BigDecimal;
import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.function.Function;
import java.util.stream.Collectors;

/**
 * POI 管理与查询服务（UC-4 管理地图的一部分）。
 * <p>设计口径：管理员录入即为「已生效」（audit_status=3），对客户端可见；
 * 删除一律改为停用（audit_status=0），不做物理删除，避免历史导航记录丢失引用。</p>
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class PoiService {

    private final PoiMapper poiMapper;
    private final FloorMapper floorMapper;

    /**
     * 查询 POI 列表。
     *
     * @param includeDisabled 是否包含已停用 POI；只有管理员能生效，普通用户一律只看生效数据
     */
    public List<ApiVO.PoiVO> list(Long floorId, String category, Boolean includeDisabled) {
        boolean withDisabled = Boolean.TRUE.equals(includeDisabled) && isAdmin();

        LambdaQueryWrapper<Poi> wrapper = new LambdaQueryWrapper<Poi>()
                .eq(floorId != null, Poi::getFloorId, floorId)
                .eq(StringUtils.hasText(category), Poi::getPoiType, category)
                .eq(!withDisabled, Poi::getAuditStatus, Poi.AUDIT_EFFECTIVE)
                .orderByAsc(Poi::getFloorId)
                .orderByAsc(Poi::getId);

        return toVOList(poiMapper.selectList(wrapper));
    }

    /**
     * 管理员录入或维护 POI。id 为空 → 新增；非空 → 修改。
     */
    @Transactional
    public ApiVO.PoiVO maintain(PoiDTO dto) {
        UserContext.CurrentUser admin = UserContext.requireAdmin();

        Floor floor = floorMapper.selectById(dto.getFloorId());
        if (floor == null) {
            throw BusinessException.notFound("楼层不存在：" + dto.getFloorId());
        }

        // 同楼层内名称不允许重复（只与生效中的 POI 比较）
        LambdaQueryWrapper<Poi> dupWrapper = new LambdaQueryWrapper<Poi>()
                .eq(Poi::getFloorId, dto.getFloorId())
                .eq(Poi::getPoiName, dto.getName())
                .eq(Poi::getAuditStatus, Poi.AUDIT_EFFECTIVE);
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
            poi.setAuditStatus(Poi.AUDIT_EFFECTIVE);
            poi.setCreatedAt(LocalDateTime.now());
        } else {
            poi = poiMapper.selectById(dto.getId());
            if (poi == null) {
                throw BusinessException.notFound("POI 不存在：" + dto.getId());
            }
        }
        // 修改时记录最后一次操作的管理员；不覆盖原有的生效/停用状态
        poi.setUploaderId(admin.getUserId());

        poi.setPoiName(dto.getName());
        poi.setPoiType(dto.getCategory());
        poi.setFloorId(dto.getFloorId());
        poi.setXPos(dto.getX());
        // 接口坐标口径：x 东、y 高、z 北；入库为 x_pos 东、y_pos 北、z_pos 高
        poi.setZPos(dto.getY() == null ? BigDecimal.ZERO : dto.getY());
        poi.setYPos(dto.getZ() == null ? BigDecimal.ZERO : dto.getZ());
        poi.setDescription(dto.getDescription());

        // 允许管理员通过 maintain 重新启用已停用的 POI
        if (Boolean.TRUE.equals(dto.getEnabled())) {
            poi.setAuditStatus(Poi.AUDIT_EFFECTIVE);
        }

        if (dto.getId() == null) {
            poiMapper.insert(poi);
        } else {
            poiMapper.updateById(poi);
        }
        return toVO(poi, floor);
    }

    /**
     * 停用 POI（UC-4 B4：不提供物理删除，以停用代替）。
     * <p>停用后客户端检索不到，但历史导航记录仍能关联到它。</p>
     */
    @Transactional
    public void disable(Long id) {
        UserContext.requireAdmin();
        Poi poi = poiMapper.selectById(id);
        if (poi == null) {
            throw BusinessException.notFound("POI 不存在：" + id);
        }
        if (Integer.valueOf(Poi.AUDIT_DISABLED).equals(poi.getAuditStatus())) {
            throw BusinessException.conflict("该 POI 已是停用状态");
        }
        poi.setAuditStatus(Poi.AUDIT_DISABLED);
        poiMapper.updateById(poi);
        log.info("POI 已停用 id={} name={}", poi.getId(), poi.getPoiName());
    }

    private boolean isAdmin() {
        UserContext.CurrentUser user = UserContext.get();
        return user != null && Integer.valueOf(UserContext.ROLE_ADMIN).equals(user.getRole());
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
                .name(p.getPoiName())
                .category(p.getPoiType())
                .floorId(p.getFloorId())
                .building(floor == null ? null : floor.getBuildingName())
                .floorNo(floor == null ? null : floor.getFloorNum())
                .x(p.getXPos())
                .y(p.getZPos())
                .z(p.getYPos())
                .description(p.getDescription())
                .uploaderId(p.getUploaderId())
                .auditStatus(p.getAuditStatus())
                .build();
    }
}
