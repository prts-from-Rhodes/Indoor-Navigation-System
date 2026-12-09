package com.qst.campusnav.service;

import com.qst.campusnav.common.BusinessException;
import com.qst.campusnav.dto.BeaconDTO;
import com.qst.campusnav.entity.Beacon;
import com.qst.campusnav.entity.Floor;
import com.qst.campusnav.mapper.BeaconMapper;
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
import java.util.Locale;
import java.util.Map;
import java.util.function.Function;
import java.util.stream.Collectors;

/**
 * 信标台账服务（UC-4 管理地图 · 信标台账维护）。
 *
 * <p>业务规则：</p>
 * <ol>
 *   <li>BR-B1：MAC 全局唯一。MAC 是定位解算时把观测值匹配到台账的唯一依据，
 *       重复会让一次观测命中两台信标，解算结果不可信。</li>
 *   <li>BR-B2：信标必须归属已存在的楼层，否则坐标无法落到任何一张楼层平面图上。</li>
 *   <li>BR-B3：停用即退出解算（{@link LocateService} 只取 status = 1 的信标），
 *       但不物理删除，现场台账与历史定位依据必须可追溯。</li>
 * </ol>
 *
 * <p>与 {@link PoiService} 的差别：POI 用 auditStatus（3 生效 / 0 停用），
 * 信标沿用建表时的 status（1 在网 / 0 停用），语义一致、字段不同，不要混用。</p>
 */
@Slf4j
@Service
@RequiredArgsConstructor
public class BeaconService {

    /** 在网 */
    public static final int STATUS_ENABLED = 1;
    /** 停用 */
    public static final int STATUS_DISABLED = 0;

    private final BeaconMapper beaconMapper;
    private final FloorMapper floorMapper;

    /**
     * 查询信标台账。
     *
     * @param floorId         按楼层过滤，可空
     * @param includeDisabled 是否含停用项；仅管理员有效，普通用户只看在网信标
     */
    public List<ApiVO.BeaconVO> list(Long floorId, Boolean includeDisabled) {
        boolean withDisabled = Boolean.TRUE.equals(includeDisabled) && isAdmin();
        // 条件固定，下沉到 Mapper；默认只返回在网信标
        return toVOList(beaconMapper.selectByCondition(floorId, withDisabled));
    }

    /**
     * 管理员录入或维护信标。id 为空 → 新增；非空 → 修改。
     */
    @Transactional
    public ApiVO.BeaconVO maintain(BeaconDTO dto) {
        UserContext.requireAdmin();

        Floor floor = floorMapper.selectById(dto.getFloorId());
        if (floor == null) {
            throw BusinessException.notFound("楼层不存在：" + dto.getFloorId());
        }

        // BR-B1：MAC 统一按大写存储与比较，避免大小写差异绕过唯一性校验
        String mac = dto.getMac().trim().toUpperCase(Locale.ROOT);
        String code = dto.getCode().trim();

        Integer status = dto.getStatus();
        if (status != null && status != STATUS_ENABLED && status != STATUS_DISABLED) {
            throw BusinessException.badRequest("status 取值只能为 1（在网）/ 0（停用）");
        }

        // uk_beacon_mac / uk_beacon_code 对停用记录同样生效，所以必须连停用项一起查，
        // 否则「停用后重装同一台信标」会绕过校验、最后撞唯一索引。
        Beacon byMac = beaconMapper.selectByMac(mac);
        Beacon byCode = beaconMapper.selectByCode(code);

        Long targetId = dto.getId();
        if (targetId == null) {
            if (byMac != null && byCode != null && !byMac.getId().equals(byCode.getId())) {
                throw BusinessException.conflict(
                        "编号 " + code + " 与 MAC " + mac + " 分属两条不同信标记录，请核对台账");
            }
            if (byMac != null && byCode != null) {
                // 编号与 MAC 同时命中同一条记录 = 同一台信标的「停用后重装」。
                // 复用原记录而不是新增，否则唯一索引必然冲突；台账里同一台信标也只应有一条。
                if (Integer.valueOf(STATUS_ENABLED).equals(byMac.getStatus())) {
                    throw BusinessException.conflict("该 MAC 与编号已存在在网信标，请直接修改：" + code);
                }
                targetId = byMac.getId();
                log.info("信标停用后重新录入，复用原记录 id={} code={} mac={}", targetId, code, mac);
            } else if (byMac != null) {
                // 只命中 MAC：说明这个 MAC 属于另一台（停用）信标，不能悄悄改它的编号
                throw BusinessException.conflict("该 MAC 已被其他信标占用：" + mac);
            } else if (byCode != null) {
                throw BusinessException.conflict("该编号已被其他信标占用：" + code);
            }
        } else {
            if (byMac != null && !byMac.getId().equals(targetId)) {
                throw BusinessException.conflict("该 MAC 已被其他信标占用：" + mac);
            }
            if (byCode != null && !byCode.getId().equals(targetId)) {
                throw BusinessException.conflict("该编号已被其他信标占用：" + code);
            }
        }

        Beacon beacon;
        if (targetId == null) {
            beacon = new Beacon();
            beacon.setStatus(status == null ? STATUS_ENABLED : status);
        } else {
            beacon = beaconMapper.selectById(targetId);
            if (beacon == null) {
                throw BusinessException.notFound("信标不存在：" + targetId);
            }
            if (status != null) {
                beacon.setStatus(status);
            } else if (dto.getId() == null) {
                // 复用的是一条停用记录，语义是「重新上线」，未显式指定时复位为在网
                beacon.setStatus(STATUS_ENABLED);
            }
        }

        beacon.setCode(code);
        beacon.setMacAddress(mac);
        beacon.setFloorId(dto.getFloorId());
        // 接口坐标口径：x 东、y 高、z 北；入库为 x_pos 东、y_pos 北、z_pos 高
        beacon.setXPos(dto.getX());
        beacon.setZPos(dto.getY() == null ? BigDecimal.ZERO : dto.getY());
        beacon.setYPos(dto.getZ() == null ? BigDecimal.ZERO : dto.getZ());
        if (dto.getInstallDate() != null) {
            beacon.setInstallDate(dto.getInstallDate());
        }

        if (dto.getId() == null && targetId == null) {
            try {
                beaconMapper.insert(beacon);
            } catch (org.springframework.dao.DuplicateKeyException e) {
                // 并发录入同一 MAC / 编号：前面的 select 拦不住，交给唯一索引兜底
                throw BusinessException.conflict("该 MAC 或编号已被其他信标占用：" + mac);
            }
        } else {
            beaconMapper.updateById(beacon);
        }
        log.info("信标台账已保存 id={} code={} mac={}", beacon.getId(), beacon.getCode(), beacon.getMacAddress());
        return toVO(beacon, floor);
    }

    /**
     * 停用信标（BR-B3：不物理删除，停用即退出解算）。
     * <p>停用后 {@link LocateService} 按 status = 1 查不到它，定位不再使用；
     * 但台账记录与历史导航记录保持可追溯。</p>
     */
    @Transactional
    public void disable(Long id) {
        UserContext.requireAdmin();
        Beacon beacon = beaconMapper.selectById(id);
        if (beacon == null) {
            throw BusinessException.notFound("信标不存在：" + id);
        }
        if (Integer.valueOf(STATUS_DISABLED).equals(beacon.getStatus())) {
            throw BusinessException.conflict("该信标已是停用状态");
        }
        // 条件更新：只有仍在网时才置 0，避免并发停用互相覆盖
        if (beaconMapper.disableById(id) == 0) {
            throw BusinessException.conflict("该信标已是停用状态");
        }
        log.info("信标已停用 id={} code={}", beacon.getId(), beacon.getCode());
    }

    private boolean isAdmin() {
        UserContext.CurrentUser user = UserContext.get();
        return user != null && Integer.valueOf(UserContext.ROLE_ADMIN).equals(user.getRole());
    }

    private List<ApiVO.BeaconVO> toVOList(List<Beacon> beacons) {
        if (beacons.isEmpty()) {
            return new ArrayList<>();
        }
        // 先把楼层一次性取回再拼装，避免逐条查楼层（N+1）
        List<Long> floorIds = beacons.stream().map(Beacon::getFloorId).distinct().toList();
        Map<Long, Floor> floorMap = floorMapper.selectByIds(floorIds).stream()
                .collect(Collectors.toMap(Floor::getId, Function.identity(), (a, b) -> a));

        List<ApiVO.BeaconVO> result = new ArrayList<>(beacons.size());
        for (Beacon b : beacons) {
            result.add(toVO(b, floorMap.get(b.getFloorId())));
        }
        return result;
    }

    private ApiVO.BeaconVO toVO(Beacon b, Floor floor) {
        return ApiVO.BeaconVO.builder()
                .id(b.getId())
                .code(b.getCode())
                .mac(b.getMacAddress())
                .floorId(b.getFloorId())
                .building(floor == null ? null : floor.getBuildingName())
                .floorNo(floor == null ? null : floor.getFloorNum())
                .x(b.getXPos())
                .y(b.getZPos())
                .z(b.getYPos())
                .status(b.getStatus())
                .statusText(Integer.valueOf(STATUS_ENABLED).equals(b.getStatus()) ? "在网" : "停用")
                .installDate(b.getInstallDate())
                .build();
    }
}
