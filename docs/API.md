# 校园室内外一体化导航系统 · 接口文档

> 版本 v1.6 ｜ 维护：彭程（后端）｜ 对应工程 `server/`（Spring Boot 4.1 + MyBatis + MySQL 8）
>
> 本文档是前后端联调的唯一契约来源。字段变更须同步修改本文档与 `server/` 代码，并在群里通知。
>
> v1.6 变更（与联调手册逐条对齐，消除静默失败）：
> 1. **轨迹格式**：`track` 统一为紧凑数组 `[[x,z],...]`；入参现在用 `JsonNode` 接收，
>    对象数组 `[{"x","z"},...]` 与「已序列化的 JSON 字符串」仍兼容。此前 `track` 声明为
>    `String`，客户端按手册传数组会直接 500；且里程解析只认 `{"x"}`，里程恒为 0。
> 2. **登录响应**新增 `serverTime`（毫秒时间戳），客户端据此校正本地时钟。
> 3. **`/api` 前缀**：`POST /api/auth/login` 与 `POST /auth/login` 等价，两种写法都可用，
>    鉴权白名单同步生效。
> 4. **信标不足**：有效信标少于 3 个时返回 `400 定位精度不足`，不再返回加权质心的伪坐标。
> 5. `LocationVO` 新增 `accuracy`（解算精度估计，米）。
> 6. 新增**位置滑动平均**（坐标层滤波，与既有 RSSI 截尾平均构成两级滤波）。
> 7. 新增**里程复核**：客户端里程与服务端轨迹推算偏差 > 20% 时以服务端为准并记 WARN。
> 8. 统一响应体升级为**四段式**，新增 `success` 布尔字段（纯增量，旧解析不受影响）。
> 9. `/nav/history` 默认每页 `20` 条（原为 10）。
> 10. token 有效期 `24h → 8h`；联调验证过期时可临时设 `JWT_EXPIRE_SECONDS=10`。
>
> 回归脚本：`tools/contract_probe.py`（18 项契约断言）。
>
> v1.5 变更（持久层与运行时升级）：Spring Boot 3.4 → 4.1，持久层由 MyBatis-Plus 换成原生 MyBatis
> （去掉 BaseMapper / Wrapper / 分页插件，全部 SQL 手写在 `resources/mapper/*.xml`）。
> **对外接口契约不变**，路径、字段、错误码均与 v1.4 一致；仅时间字段的解析放宽：
> `time` 现在同时接受 `HH:mm` 与 `HH:mm:ss`，避免课表导入传 `08:00` 被判 500。
>
> v1.4 变更（补齐 UC-4 管理地图写入侧）：新增 `/floor/maintain`（楼层与地图资源维护）、
> `/course/import`（课程目录批量导入，按课程代码 upsert）、`/schedule/maintain`（排课维护，
> 即教室状态维护，写入前拦截学生撞课与教室撞课）。至此 uc-4 四项维护全部可用。
> 另修正一处 NPE：课程未指派教师时，课表装配会对不可变 Map 取 null 键抛异常。
>
> v1.3 变更（定位算法对照开源项目 megagao/IndoorPos 完善）：新增 RSSI 滑动窗口截尾平均预处理、
> 高度补偿平面距离、≥4 信标 C(n,3) 组合加权三边定位；`LocationVO` 新增 `algorithm` 字段；
> 定位参数全部移入 `application.yml` 并新增现场标定工具 `tools/calibrate_rssi.py`。
>
> v1.2 变更（补齐 UC-4 信标台账维护）：新增 `/beacon/list`、`/beacon/maintain`、
> `DELETE /beacon/{id}` 三个接口；信标用 `status`（1 在网 / 0 停用）表达生命周期，
> 与 POI 的 `auditStatus`（3/0）语义一致但字段不同，不要混用。
>
> v1.1 变更（对齐《需求分析与系统设计 v4》）：`/poi/list` 新增 `includeDisabled`；
> `DELETE /poi/{id}` 由物理删除改为**停用**（`auditStatus=0`）；POI 新增
> `uploaderId` / `auditStatus`；新增 `/floor/list` 楼层与模型资源接口；
> 数据库字段按文档改名，对外 JSON 字段名保持不变。

---

## 一、通用约定

### 1.1 基础信息

| 项 | 值 |
|---|---|
| Base URL（本机） | `http://localhost:8080` |
| 网关前缀 | `/api`（可选）。`/api/auth/login` 与 `/auth/login` 完全等价，由服务端过滤器统一剥离，鉴权白名单同步生效 |
| 协议 | HTTP / JSON，`Content-Type: application/json; charset=UTF-8` |
| 时间格式 | `yyyy-MM-dd HH:mm:ss`（时区 `Asia/Shanghai`） |
| 坐标单位 | 米，局部直角坐标系（X 东 / Z 北 / Y 上） |

> **关于 `/api` 前缀**：手册约定的对外地址带 `/api`，Unity 客户端与既有探针脚本用的是裸路径。
> 服务端两种都接受（`ApiPrefixFilter` 在进入 DispatcherServlet 前剥离前缀），因此**不必改客户端**，
> 也不需要把两套路径各写一遍。新代码建议统一按手册写 `/api/...`。

> **关于字段命名**：数据库表的字段按《需求分析与系统设计》3.2.1～3.2.3 落地
> （`poi_name` / `poi_type` / `x_pos` / `y_pos` / `uploader_id` / `audit_status` /
> `building_name` / `floor_num` / `map_file` / `mac_address` / `role_type` /
> `total_distance` / `track_points`）。**对外 JSON 仍保持本文档的精简字段名**
> （`name` / `category` / `x` / `y` / `z` / `mileage` / `track` / `role`），
> 由 `resources/mapper/*.xml` 的 `resultMap` 做列名映射。
> 前端按本文档取值即可，不要照抄建表字段名。


### 1.2 认证方式

除 `/auth/login`、`/auth/register`、`/health` 外，所有接口都必须携带请求头：

```
Authorization: Bearer <token>
```

token 由登录接口返回，有效期 **8 小时**（`expiresIn = 28800` 秒）。缺失或过期返回 `401`。

> 联调时如需验证过期链路，启动加 `--campusnav.jwt.expire-seconds=10`（或环境变量
> `JWT_EXPIRE_SECONDS=10`），10 秒后所有业务接口即返回 401，无需等 8 小时。

### 1.3 统一响应体

```json
{
  "success": true,
  "code": 0,
  "msg": "ok",
  "data": { }
}
```

| 字段 | 类型 | 说明 |
|---|---|---|
| `success` | boolean | 成功标志，等价于 `code == 0`；供客户端一次判断，属增量字段 |
| `code` | int | `0` 表示成功，其余为错误码 |
| `msg` | string | 提示信息，可直接用于界面提示 |
| `data` | object / array / null | 业务数据，失败时为 `null` |

### 1.4 错误码

| HTTP | code | 含义 | 典型场景 |
|---|---|---|---|
| 200 | 0 | 成功 | — |
| 400 | 400 | 参数错误 | 必填项缺失、坐标非法、RSSI 超范围 |
| 401 | 401 | 未认证 | 未带 token、token 过期、密码错误 |
| 403 | 403 | 无权限 | 非管理员调用维护接口、操作他人记录 |
| 404 | 404 | 资源不存在 | POI / 导航记录 / 楼层不存在；**路径不存在**（接口未实现或拼写错误） |
| 405 | 405 | 方法不支持 | 对只读接口发 POST/PUT，响应会回显允许的方法 |
| 409 | 409 | 状态冲突 | 重复结束导航、课时冲突、名称重复、并发重复提交 |
| 500 | 500 | 服务端异常 | 数据库错误等；**只返回固定文案，不回传异常原文** |

### 1.5 角色编码

| 值 | 角色 | 说明 |
|---|---|---|
| 1 | 管理员 | 可维护楼层、信标、课表与 POI 数据 |
| 2 | 学生 | 可查看定位、发起导航、查课表、查历史 |
| 3 | 老师 | 具备学生的全部能力（本阶段不展开差异化权益） |

> 该口径来自《需求分析与系统设计 v5》2.1.1 与 3.2.2，前后端一律以它为准。

### 1.6 状态编码

**导航记录 `status`**

| 值 | 含义 | 说明 |
|---|---|---|
| 1 | 进行中 | 由 `/nav/start` 创建 |
| 2 | 已完成 | 由 `/nav/finish` 迁移，写轨迹与里程 |
| 3 | 已取消 | 由 `/nav/abort` 迁移，不写轨迹与里程 |

**信标 `status`**：`0` 停用 ｜ `1` 启用

**POI `auditStatus`**：`3` 生效（客户端可见）｜ `0` 停用（仅管理端可见）

> 系统不设众包提交与审核流程，管理员录入即生效（`auditStatus=3`）。
> 客户端**只能**看到 `auditStatus=3` 的 POI，停用项一律不下发。


---

## 二、认证接口

### 2.1 登录

`POST /auth/login` ｜ 无需 token

**请求体**

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `username` | string | 是 | 用户名 |
| `password` | string | 是 | 明文密码，服务端用 BCrypt 校验 |

```json
{ "username": "student", "password": "123456" }
```

**响应**

```json
{
  "success": true,
  "code": 0,
  "msg": "登录成功",
  "data": {
    "token": "eyJhbGciOiJIUzI1NiJ9...",
    "tokenType": "Bearer",
    "expiresIn": 28800,
    "serverTime": 1796780034485,
    "userId": 3,
    "username": "student",
    "realName": "李同学",
    "role": 2
  }
}
```

| 字段 | 类型 | 说明 |
|---|---|---|
| `token` | string | JWT，后续所有请求放到 `Authorization` 头 |
| `tokenType` | string | 固定 `Bearer` |
| `expiresIn` | long | 有效期（秒），默认 `28800`（8 小时） |
| `serverTime` | long | 服务端签发时刻，**毫秒**时间戳；客户端据此校正本地时钟 |
| `userId` | long | 用户 id |
| `role` | int | 角色，见 1.5 |

> `serverTime` 的用法：客户端算出 `clockOffset = serverTime - 本地当前毫秒`，
> 之后判断「token 是否过期」一律用 `本地时间 - clockOffset` 与签发时刻比较，
> 避免设备时钟漂移导致「本地以为还有效、服务端已 401」。

**错误**：`401` 用户名或密码错误

### 2.2 注册

`POST /auth/register` ｜ 无需 token

**请求体**

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `username` | string | 是 | 3-50 字符，全局唯一 |
| `password` | string | 是 | 6-64 字符 |
| `realName` | string | 否 | 真实姓名，≤50 字符 |
| `role` | int | 是 | 2 学生 / 3 老师（管理员 1 不开放自助注册） |

```json
{ "username": "zhangsan", "password": "123456", "realName": "张三", "role": 2 }
```

**响应**：同 2.1 登录响应（注册成功即登录）

**错误**：`409` 用户名已存在；`400` 角色或长度不合法；`403` 试图注册管理员

> 并发注册同名账号时，由 `uk_user_username` 唯一索引兜底，同样返回 `409`「用户名已存在」，
> 不会出现 `500`。

---

## 三、导航接口（UC-2 发起导航 / UC-3 中断退出）

### 3.1 发起导航

`POST /nav/start` ｜ 需登录

**请求体**

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `endPoiId` | long | 是 | 终点 POI id |
| `startPoiId` | long | 否 | 起点 POI id，为空表示从当前位置出发 |
| `startX` | decimal | 否 | 实际起点 X 坐标，优先级高于 `startPoiId` 的坐标 |
| `startZ` | decimal | 否 | 实际起点 Z 坐标 |

```json
{ "endPoiId": 6, "startPoiId": 1 }
```

**响应**

```json
{
  "code": 0,
  "msg": "导航已发起",
  "data": {
    "navId": 12,
    "status": 1,
    "startPoiId": 1,
    "startPoiName": "401 教室",
    "endPoiId": 6,
    "endPoiName": "501 教室",
    "endFloorId": 2,
    "endPoiX": 331.500,
    "endPoiY": 18.910,
    "endPoiZ": 20.430,
    "startTime": "2026-11-30 16:20:31"
  }
}
```

**业务规则**

1. 终点 POI 必须存在且 `auditStatus=3`，否则 `404` / `400`
2. 同一用户不允许同时存在两条「进行中」的导航，否则 `409`
3. `navId` 是后续所有导航操作的凭据

> **并发保证**：该规则由数据库唯一索引兜底（`t_nav_record.uk_nav_ongoing_user`），
> 不是仅靠应用层判断。多个请求同时发起时，**只有一个能拿到 `navId`**，其余一律 `409`
> 「已有进行中的导航，请先完成或中断」。客户端可以放心把「发起导航」绑在按钮上。

### 3.2 上报 BLE 信号并解算

`POST /nav/beacon` ｜ 需登录

客户端扫描到信标后调用，服务端解算坐标。**算法实现对照开源参考项目
[megagao/IndoorPos](https://github.com/megagao/IndoorPos)**：RSSI 预处理去极端值、
高度补偿、多信标组合加权三边定位。请求协议不变，平滑在服务端按 `navId` 会话自动完成。

**请求体**

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `navId` | long | 是 | 导航记录 id |
| `signals` | array | 是 | 信号列表，至少 1 条 |
| `signals[].mac` | string | 是 | 信标 MAC，格式 `AA:BB:CC:DD:EE:FF` |
| `signals[].rssi` | double | 是 | 信号强度 dBm，范围 -120 ~ 0 |

```json
{
  "navId": 12,
  "signals": [
    { "mac": "48:87:2D:9E:6B:34", "rssi": -68 },
    { "mac": "48:87:2D:9E:6B:35", "rssi": -72 },
    { "mac": "48:87:2D:9E:4A:80", "rssi": -75 }
  ]
}
```

**响应**

```json
{
  "success": true,
  "code": 0,
  "msg": "解算成功",
  "data": {
    "floorId": 2,
    "x": 337.214,
    "y": 18.890,
    "z": 19.876,
    "source": "ble",
    "algorithm": "trilateration_combo_weighted",
    "beaconCount": 4,
    "accuracy": 0.412,
    "timestamp": "2026-11-30 16:21:02"
  }
}
```

| 字段 | 说明 |
|---|---|
| `algorithm` | 本次使用的解算算法，见下表；客户端可据此调整精度提示 |
| `beaconCount` | 实际参与解算的信标数（已按楼层分组、过滤弱信号） |
| `accuracy` | 解算精度估计（米）：各信标「观测距离」与「到解算点的几何距离」之差的均方根。布设良好时 0.3~0.8 m，遮挡严重可到 2 m 以上；客户端可据此提示「请原地停留重采」 |

**算法说明（流水线）**

| 步骤 | 做法 | 参考出处 |
|---|---|---|
| 1. RSSI 预处理 | 按 `navId` 为每个 MAC 保留最近 5 轮样本，排序后两端各去掉 25% 再取均值，抑制偶发跳变 | IndoorPos 3.3「去掉 RSSI 排序后两边的极端值再求均值」 |
| 2. 测距 + 高度补偿 | `d = 10^((P1m - RSSI)/(10×n))`；再用 `d_plane = √(d² - h²)` 把直线距离修正为平面距离，`h` = 信标 `z_pos` 与终端离地高度之差 | IndoorPos 3.1 高度补偿法 |
| 3. 楼层裁决 | 信标按 `floorId` 分组，取观测数最多的楼层（同一时刻只可能在一层） | 本系统 |
| 4. **信标数门槛** | 有效信标 **< 3 个直接返回 400**，不做任何猜测性定位 | 联调手册 4.3 |
| 5. 三边定位 | 3 个信标：最小二乘线性化解 `AᵀA·p = Aᵀb`；**≥4 个信标：枚举 C(n,3) 组合分别解算，再按 `1/Σd` 加权平均**（远处信标误差大、权重低） | IndoorPos 3.2.1 / 3.2.2 |
| 6. 几何退化兜底 | 信标数够但**全部组合共线**（二维无唯一解）时，改用 `1/d²` 距离加权质心，结果落在信标之间，不跳到走廊尽头 | 本系统 |
| 7. 位置滑动平均 | 会话内保留最近 5 次解算坐标取均值，抑制单轮抖动；代价是约 2 秒位置滞后（1 Hz 上报） | 联调手册 5.1 |

`algorithm` 取值：

| 值 | 含义 |
|---|---|
| `trilateration` | 3 信标单一最小二乘解 |
| `trilateration_combo_weighted` | ≥4 信标 C(n,3) 组合加权解 |
| `weighted_centroid` | 几何退化兜底（信标数 ≥3 但共线） |

> **注意**：`weighted_centroid` 只在「信标数 ≥3 但几何共线」时出现，不会再因为
> 「信标不足 3 个」而返回。信标不足时接口直接 400，客户端必须提示用户靠近信标重试。

**可配置参数**（`server/src/main/resources/application.yml` → `campusnav.locate`）：

| 参数 | 默认 | 说明 |
|---|---|---|
| `rssi-at-1m` | `-62.0` | 1 米处参考 RSSI（`P1m`） |
| `path-loss-exponent` | `2.3` | 路径损耗指数 `n`，障碍物越多越大 |
| `device-height` | `1.2` | 终端离地高度（米），用于高度补偿 |
| `smoothing-window` | `5` | 每 MAC 的 RSSI 平滑窗口轮数 |
| `smoothing-trim-ratio` | `0.25` | 排序后两端各丢弃的比例 |

> `P1m` 与 `n` 需用现场实测数据标定：`tools/calibrate_rssi.py` 按 IndoorPos 的方法，
> 在 0.2~14 m 内每 0.2 m 采一点、每点多次采样取均值，再对 `RSSI ~ log10(d)` 做线性回归，
> 直接输出可粘贴进 `application.yml` 的 `p0` 与 `n`。用法见脚本头注释。

> ⚠️ 现场台账中 4 层、5 层的 3 个信标沿走廊一字排开（X/Z 近似共线），二维三边定位会退化。
> 要获得真实二维精度，同层信标需**非共线**布设（例如在走廊对侧墙面再加 1 个）。
> 共线时后端自动走加权质心并在响应里标 `algorithm=weighted_centroid`，不会报错；
> 但**信标数本身不足 3 个**是硬错误，会直接 400。

> 高频实时坐标**不入库**，只在进程内缓存最近一次解算结果，供 `GET /nav/location` 拉取
> （设计文档 3.2.1）。无匹配信标或信号过弱时返回 400 且不更新缓存，不伪造坐标（uc-1 A1/A2）。

**错误**

| HTTP | 场景 |
|---|---|
| 400 | MAC 未匹配到启用信标 / 信号全部弱于 -100 dBm / **有效信标少于 3 个（定位精度不足）** |
| 403 | 非本人记录 |
| 409 | 导航已结束 |

### 3.3 拉取最近解算坐标

`GET /nav/location?navId=12` ｜ 需登录

客户端以固定频率（建议 1-2 秒）轮询，拿到坐标后用插值（Lerp）平滑移动角色。

**响应**：同上 3.2 的 `data` 结构

**错误**：`404` 该导航尚未解算过位置（先调 `/nav/beacon`）

### 3.4 正常完成导航

`POST /nav/finish` ｜ 需登录

**请求体**

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `navId` | long | 是 | 导航记录 id |
| `mileage` | decimal | 否 | 里程（米），不传则由轨迹自动推算 |
| `track` | array / string | 否 | 轨迹点。**推荐紧凑数组** `[[x,z],...]`；对象数组与已序列化字符串也兼容 |

**`track` 格式（按手册约定，推荐第一种）**

```json
{ "navId": 12, "track": [[331.5, 20.43], [335.2, 19.88]] }
```

兼容写法（老客户端 / 需要携带高度与时间戳时）：

```json
{
  "navId": 12,
  "track": [
    { "x": 331.5, "y": 18.91, "z": 20.43, "t": "2026-11-30 16:20:35" },
    { "x": 335.2, "y": 18.90, "z": 19.88, "t": "2026-11-30 16:20:40" }
  ]
}
```

```json
{ "navId": 12, "track": "[[331.5,20.43],[335.2,19.88]]" }
```

> 三种写法都会被归一化成同一份 JSON 文本落库（`t_nav_record.track_points`），
> 里程一律按**平面 X-Z** 逐点累加计算，Y（高度）不参与。

**里程口径**

1. 传了 `track` 时，服务端按轨迹推算里程；
2. 同时传了 `mileage` 且两者相差 **≤ 20%**，采用客户端值（采样率更高，更贴近真实路径）；
3. 相差 **> 20%**，判定客户端上报异常，**强制采用服务端值**并记 WARN 日志；
4. 没传 `track` 时直接用客户端 `mileage`。

**响应**

```json
{
  "success": true,
  "code": 0,
  "msg": "导航已完成",
  "data": {
    "id": 12,
    "startPoiId": 1,
    "startPoiName": "401 教室",
    "endPoiId": 6,
    "endPoiName": "501 教室",
    "startTime": "2026-11-30 16:20:31",
    "endTime": "2026-11-30 16:23:10",
    "status": 2,
    "mileage": 12.37,
    "trackPoints": 2,
    "withTrack": true,
    "track": "[[331.5,20.43],[335.2,19.88]]"
  }
}
```

> `data.track` 返回的是**字符串**（数据库原文），内容为 `[[x,z],...]` 形式的合法 JSON，
> 客户端需再解析一次；列表接口默认不返回该字段（`withTrack=false`）。

**业务规则**：只有 `status = 1` 的记录可以完成，重复调用返回 `409`

> **并发保证**：终态迁移用的是「带 `status = 1` 条件的更新」，受影响行数为 0 即判定已被抢先结束。
> 所以 `/nav/finish`、`/nav/abort` 混合并发打同一条记录时，**只有一个请求返回 200**，
> 另一个必然 `409`，记录不会出现「既算完成又算中断」的中间状态。

### 3.5 中断导航

`POST /nav/abort` ｜ 需登录

```json
{ "navId": 12 }
```

**响应**：同 3.4，但 `status = 3`、`mileage` 与 `track` 均为 `null`

**业务规则**：中断是终态，**不保存轨迹与里程**（与需求文档「中断退出不写入轨迹数据」一致）

### 3.6 历史记录分页

`GET /nav/history?page=1&size=20&withTrack=false` ｜ 需登录

| 参数 | 类型 | 必填 | 默认 | 说明 |
|---|---|---|---|---|
| `page` | long | 否 | 1 | 页码，从 1 开始 |
| `size` | long | 否 | 20 | 每页条数，上限 200 |
| `withTrack` | boolean | 否 | false | 是否返回完整轨迹 |

**响应**

```json
{
  "code": 0,
  "msg": "ok",
  "data": {
    "records": [
      {
        "id": 12,
        "startPoiId": 1,
        "startPoiName": "401 教室",
        "endPoiId": 6,
        "endPoiName": "501 教室",
        "startTime": "2026-11-30 16:20:31",
        "endTime": "2026-11-30 16:23:10",
        "status": 2,
        "mileage": 12.37,
        "trackPoints": 86,
        "withTrack": false
      }
    ],
    "total": 1,
    "page": 1,
    "size": 20
  }
}
```

> 这是需求文档中的「多级联查」：用户 → 导航记录 → 轨迹点。列表页默认不返回轨迹（`trackPoints` 只给点数），点击某条记录后再调 3.7 取完整轨迹。

### 3.7 单条记录详情（含完整轨迹）

`GET /nav/{id}` ｜ 需登录

**响应**：同 3.4 的 `data` 结构，`track` 为完整轨迹 JSON

**错误**：`403` 查看他人记录（管理员除外）；`404` 记录不存在

---

## 四、地图资源接口（UC-4 管理地图：POI / 信标 / 楼层）

### 4.1 查询 POI 列表

`GET /poi/list?floorId=2&category=classroom` ｜ 需登录

| 参数 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `floorId` | long | 否 | 按楼层过滤，不传返回全部 |
| `category` | string | 否 | 按分类过滤：`classroom` / `office` / `toilet` / `stairs` / `exit` / `canteen` |
| `includeDisabled` | boolean | 否 | 是否返回已停用 POI，默认 `false`。**仅管理员传了才生效**，普通用户传了也只返回生效数据 |

**响应**

```json
{
  "code": 0,
  "msg": "ok",
  "data": [
    {
      "id": 6,
      "name": "501 教室",
      "category": "classroom",
      "floorId": 2,
      "building": "双理楼",
      "floorNo": 5,
      "x": 331.500,
      "y": 18.910,
      "z": 20.430,
      "description": "五楼东侧",
      "uploaderId": 1,
      "auditStatus": 3
    }
  ]
}
```

| 字段 | 类型 | 说明 |
|---|---|---|
| `x` | decimal | 东向坐标（对应 `x_pos`） |
| `y` | decimal | 高度（对应 `z_pos`） |
| `z` | decimal | 北向坐标（对应 `y_pos`） |
| `uploaderId` | long | 最后录入／维护该 POI 的管理员 id |
| `auditStatus` | int | `3` 生效 / `0` 停用，见 1.6 |

> 坐标口径容易搞混：接口的 `y` 是**高度**，接口的 `z` 是**北向**；
> 而数据库里 `y_pos` 存北向、`z_pos` 存高度。客户端只认接口字段，不要交叉使用。

### 4.2 录入 / 维护 POI（管理员）

`POST /poi/maintain` ｜ 需登录 **且 role = 1**

**请求体**

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `id` | long | 否 | 为空 = 新增；非空 = 修改 |
| `name` | string | 是 | ≤100 字符，同楼层内不可与**生效中**的 POI 重名 |
| `category` | string | 是 | ≤30 字符 |
| `floorId` | long | 是 | 所属楼层 |
| `x` | decimal | 是 | 东向坐标（米） |
| `y` | decimal | 否 | 高度（米），不传按 `0` 处理 |
| `z` | decimal | 否 | 北向坐标（米），不传按 `0` 处理 |
| `description` | string | 否 | ≤255 字符 |
| `enabled` | boolean | 否 | 置 `true` 可把已停用的 POI **重新启用**；不传则保持原状态 |

```json
{
  "name": "404 实验室",
  "category": "classroom",
  "floorId": 1,
  "x": 361.5,
  "y": 14.5,
  "z": 17.4,
  "description": "四楼西侧新增"
}
```

**响应**：返回保存后的 POI（结构同 4.1 的数组元素）

**错误**：`403` 非管理员；`404` 楼层不存在；`409` 同楼层重名

### 4.3 停用 POI（管理员）

`DELETE /poi/{id}` ｜ 需登录 **且 role = 1**

> 语义是**停用**，不是物理删除。《需求分析与系统设计》B4 明确「不提供删除操作，
> 以停用代替」，避免历史导航记录失去 POI 引用。数据仍在表中，`auditStatus` 置 `0`。

**响应**：`{ "code": 0, "msg": "已停用", "data": null }`

停用后：
- `GET /poi/list` 默认不再返回它；
- 管理员传 `includeDisabled=true` 仍可查到；
- 历史导航记录、课表对它的引用不受影响；
- 需要恢复时调 `POST /poi/maintain` 带上 `"enabled": true`。

**错误**：`403` 非管理员；`404` POI 不存在；`409` 该 POI 已处于停用状态

### 4.4 楼层与模型资源（客户端加载 3D 场景用）

`GET /floor/list?building=双理楼` ｜ 需登录

| 参数 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `building` | string | 否 | 按楼栋名过滤，不传返回全部楼层 |

**响应**

```json
{
  "code": 0,
  "msg": "ok",
  "data": [
    {
      "id": 1,
      "buildingName": "双理楼",
      "floorNum": 4,
      "floorName": "四楼",
      "mapFile": "Addressables/Indoor/shuangli_4F",
      "mapWidth": 120.000,
      "mapHeight": 60.000
    }
  ]
}
```

| 字段 | 说明 |
|---|---|
| `mapFile` | 该楼层 3D 模型／遥感图的 Addressables 地址，客户端按它加载场景 |
| `mapWidth` / `mapHeight` | 地图尺寸（米），用于把后端解算坐标换算成场景坐标 |

> 客户端拿到坐标后的摆放公式：`localX = x`、`localZ = z`、`localY = y`（层内平面定位时 `y` 为信标平均高度）。`mapWidth/mapHeight` 只用于边界裁剪与缩放校验。

**维护楼层（管理员）** `POST /floor/maintain` ｜ 需管理员

`id` 为空新增，非空修改；`(buildingName, floorNum)` 全局唯一，重复返回 `409`。

```json
{
  "id": null,
  "buildingName": "双理楼",
  "floorNum": 4,
  "floorName": "四楼",
  "mapFile": "Addressables/Indoor/shuangli_4F",
  "mapWidth": 120.0,
  "mapHeight": 60.0
}
```

**响应** 同 4.4 单条 `FloorVO`。

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `id` | long | 否 | 为空新增，非空修改 |
| `buildingName` | string | 是 | 楼栋名称，≤50 字 |
| `floorNum` | int | 是 | 楼层号，-5～99，同楼唯一 |
| `floorName` | string | 是 | 楼层显示名，如「四楼」 |
| `mapFile` | string | 否 | Addressables 地址，**可为空**：先建档后补模型 |
| `mapWidth` / `mapHeight` | decimal | 否 | 地图尺寸（米），不传按 0 |

**错误**：`400` 楼层号越界／名称为空；`403` 非管理员；`404` id 不存在；`409` 同楼同层号重复

### 4.5 查询信标台账

`GET /beacon/list?floorId=2&includeDisabled=true` ｜ 需登录

| 参数 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `floorId` | long | 否 | 按楼层过滤，不传返回全部 |
| `includeDisabled` | boolean | 否 | 是否返回停用信标，默认 `false`。**仅管理员传了才生效**，普通用户传了也只返回在网信标 |

**响应**

```json
{
  "code": 0,
  "msg": "ok",
  "data": [
    {
      "id": 1,
      "code": "SL-4-01",
      "mac": "48:87:2D:9E:6B:34",
      "floorId": 1,
      "building": "双理楼",
      "floorNo": 4,
      "x": 12.500,
      "y": 2.800,
      "z": 36.200,
      "status": 1,
      "statusText": "在网",
      "installDate": "2026-11-20"
    }
  ]
}
```

| 字段 | 类型 | 说明 |
|---|---|---|
| `code` | string | 信标编号，全局唯一 |
| `mac` | string | 对应 `mac_address`，定位时用它匹配观测值 |
| `x` / `y` / `z` | decimal | 与 POI 同口径：`x` 东向、`y` 高度、`z` 北向 |
| `status` | int | `1` 在网 / `0` 停用，见 1.6 |
| `statusText` | string | `在网` / `停用`，可直接显示 |
| `installDate` | string | 安装日期 `yyyy-MM-dd`，可为 `null` |

### 4.6 录入 / 维护信标（管理员）

`POST /beacon/maintain` ｜ 需登录 **且 role = 1**

**请求体**

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `id` | long | 否 | 为空 = 新增；非空 = 修改 |
| `code` | string | 是 | 信标编号，≤20 字符，**全局唯一**（`uk_beacon_code`） |
| `mac` | string | 是 | 格式 `AA:BB:CC:DD:EE:FF`，**全局唯一**（`uk_beacon_mac`）；服务端统一转大写存储 |
| `floorId` | long | 是 | 所属楼层，必须已存在 |
| `x` | decimal | 是 | 东向坐标（米） |
| `y` | decimal | 否 | 高度（米），不传按 `0` 处理 |
| `z` | decimal | 否 | 北向坐标（米），不传按 `0` 处理 |
| `status` | int | 否 | `1` 在网 / `0` 停用，不传新增视为在网、修改保持原状态 |
| `installDate` | string | 否 | `yyyy-MM-dd` |

```json
{
  "code": "SL-4-08",
  "mac": "48:87:2D:9E:6B:3A",
  "floorId": 1,
  "x": 88.5,
  "y": 2.8,
  "z": 41.0,
  "status": 1
}
```

**响应**：返回保存后的信标（结构同 4.5 的数组元素）

**错误**：`400` MAC 格式非法或 `status` 取值非 0/1；`403` 非管理员；
`404` 楼层不存在 / 信标不存在；`409` MAC 或编号已被占用

> MAC 唯一是硬约束：它是定位解算把一次观测匹配到台账的唯一依据，重复会让一次观测
> 同时命中两台信标，解算结果不可信（设计文档 BR-B1）。

### 4.7 停用信标（管理员）

`DELETE /beacon/{id}` ｜ 需登录 **且 role = 1**

> 与 POI 同口径：语义是**停用**，不是物理删除。停用后 `/nav/beacon` 解算只取
> `status = 1` 的信标，该信标立即退出定位；但台账记录与历史导航记录保持可追溯（BR-B3）。

**响应**：`{ "code": 0, "msg": "已停用", "data": null }`

停用后：
- `GET /beacon/list` 默认不再返回它；
- 管理员传 `includeDisabled=true` 仍可查到；
- 需要恢复时调 `POST /beacon/maintain` 带 `id` + `"status": 1`。

**错误**：`403` 非管理员；`404` 信标不存在；`409` 该信标已处于停用状态

### 4.8 批量导入课程目录（管理员）

`POST /course/import` ｜ 需管理员

按**课程代码 upsert**：代码已存在则更新名称／教师／学分，不存在则新增。整批一个事务，
任一条非法（批内代码重复、教师不存在）整批回滚，不会出现「导了一半」。

**请求**

```json
{
  "courses": [
    { "code": "SE101", "name": "软件工程综合设计", "teacherId": 2, "credit": 3.0 },
    { "code": "SE102", "name": "数据库原理", "teacherId": null, "credit": 3.5 }
  ]
}
```

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `code` | string | 是 | 课程代码，≤30 字，**全局唯一**，upsert 匹配键；服务端统一转大写去空格 |
| `name` | string | 是 | 课程名称，≤100 字 |
| `teacherId` | long | 否 | 授课教师（`t_user.id`）；**可为空**，先建目录后指派教师是常态 |
| `credit` | decimal | 否 | 学分，0～99.9 |

**响应**

```json
{
  "code": 0,
  "msg": "导入完成",
  "data": { "total": 2, "inserted": 1, "updated": 1, "courseIds": [1, 4] }
}
```

**错误**：`400` 列表为空／批内代码重复／教师不存在；`403` 非管理员

---

## 五、课表与教室状态接口（UC-5）

### 5.1 个人课表

`GET /schedule/list` ｜ 需登录

**响应**

```json
{
  "code": 0,
  "msg": "ok",
  "data": [
    {
      "id": 1,
      "courseCode": "SE101",
      "courseName": "软件工程综合设计",
      "teacherName": "张老师",
      "weekDay": 1,
      "startTime": "08:00",
      "endTime": "09:40",
      "weekStart": 1,
      "weekEnd": 18,
      "poiId": 1,
      "classroomName": "401 教室",
      "building": "双理楼",
      "floorNo": 4
    }
  ]
}
```

`weekDay`：1 周一 … 7 周日

### 5.2 教室实时状态

`GET /schedule/classroom-status?poiId=1` 或 `?floorId=1` ｜ 需登录

| 参数 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `poiId` | long | 否 | 指定教室，返回单条 |
| `floorId` | long | 否 | 指定楼层，返回该层全部教室 |

`poiId` 与 `floorId` 至少传一个（都传时以 `poiId` 为准）。

**响应**

```json
{
  "code": 0,
  "msg": "ok",
  "data": [
    {
      "poiId": 1,
      "classroomName": "401 教室",
      "status": "busy",
      "statusText": "上课中",
      "courseName": "软件工程综合设计",
      "teacherName": "张老师",
      "timeRange": "08:00-09:40",
      "minutesToStart": 0
    }
  ]
}
```

| 字段 | 说明 |
|---|---|
| `status` | `busy` 上课中 / `idle` 空闲 / `unknown` 未知 |
| `minutesToStart` | 距离下一节课开始还有多少分钟；正在上课为 `0`；当天已无课或状态未知为 `null` |

**判定规则**：服务端取当前时间 → 换算星期 → 查该教室当天的排课 → 当前时间落在 `[startTime, endTime]` 内判为 `busy`；当天无课但该教室**有过排课记录**判为 `idle`，并给出最近一节课的倒计时；该教室在整张课表里**从未排过课**，判为 `unknown`，不臆断为空闲（对应设计文档 C3）。

> 客户端可用 `minutesToStart <= 5` 触发「上课前 5 分钟提醒」弹窗。`unknown` 建议用灰色标签，不要渲染成绿色「空闲」，否则会误导学生去占座。

### 5.3 维护排课（管理员，即教室状态维护）

`POST /schedule/maintain` ｜ 需管理员

教室状态不是一张状态表，而是由排课实时推导（见 5.2 判定规则），所以**维护教室可用状态的唯一入口就是维护排课**。

`id` 为空新增，非空修改。写入前做两类冲突拦截，命中返回 `409`：

1. 该学生在同一星期、同一教学周区间内已有时间重叠的课；
2. 该教室在同一星期、同一教学周区间内已被其他课占用。

**请求**

```json
{
  "id": null,
  "userId": 3,
  "courseId": 1,
  "poiId": 1,
  "weekDay": 1,
  "startTime": "08:00",
  "endTime": "09:40",
  "weekStart": 1,
  "weekEnd": 18
}
```

| 字段 | 类型 | 必填 | 说明 |
|---|---|---|---|
| `id` | long | 否 | 为空新增，非空修改 |
| `userId` | long | 是 | 课表所属用户（`t_user.id`） |
| `courseId` | long | 是 | 课程（`t_course.id`） |
| `poiId` | long | 是 | 上课教室，必须是**已生效**且 `category = classroom` 的 POI |
| `weekDay` | int | 是 | 1 周一 … 7 周日 |
| `startTime` / `endTime` | string | 是 | 同时接受 `08:00` 与 `08:00:00`，需满足 `endTime > startTime` |
| `weekStart` / `weekEnd` | int | 否 | 教学周范围，默认 1 / 18，`weekEnd >= weekStart` |

**响应** 同 5.1 单条 `ScheduleVO`。

**错误**：`400` 时间倒挂／教学周倒挂／POI 不是教室／教室已停用；`403` 非管理员；`404` 用户、课程、教室或排课记录不存在；`409` 学生撞课或教室撞课

> 并发说明：两类冲突判定与写入同处一个事务，但未加唯一索引兜底（时间段冲突无法用普通唯一键表达）。同一时刻多个管理员给同一教室排同一时段，理论上仍可能都通过，现场按「单人维护」使用。`tests`/`tools` 下另有并发回归脚本覆盖导航建单与结束。

---

## 六、其它

### 6.1 健康检查

`GET /health` ｜ 无需 token

```json
{ "code": 0, "msg": "ok", "data": { "service": "campus-nav-server", "status": "UP", "time": "2026-11-30T16:20:00" } }
```

### 6.2 演示账号

| 账号 | 密码 | 角色 |
|---|---|---|
| `admin` | `123456` | 管理员（1） |
| `teacher` | `123456` | 老师（3） |
| `student` | `123456` | 学生（2） |

首次启动时自动写入（库中已有用户则跳过）。

### 6.3 联调建议顺序

```
1. GET  /health                     确认服务已启动
2. POST /auth/login                 拿 token
3. GET  /floor/list                 拿楼层与 mapFile，加载场景
4. GET  /poi/list                   确认 POI 数据已初始化
5. POST /nav/start                  发起导航，拿 navId
6. POST /nav/beacon                 模拟上报 3 个信标信号 → 拿坐标
7. GET  /nav/location?navId=x       轮询位置
8. POST /nav/finish 或 /nav/abort   结束导航
9. GET  /nav/history                查看历史记录
10. GET /schedule/list              查课表
11. GET /schedule/classroom-status  查教室状态
12. GET /beacon/list                查信标台账（管理员加 includeDisabled=true）
13. POST /beacon/maintain           录 / 改信标（管理员）
14. DELETE /beacon/{id}             停用信标（管理员）
15. POST /floor/maintain            录 / 改楼层与地图资源（管理员）
16. POST /course/import             批量导入课程目录（管理员）
17. POST /schedule/maintain         维护排课 = 维护教室状态（管理员）
```

### 6.4 curl 快速验证

```bash
# 1. 登录并提取 token（需要 jq，没有的话手动复制）
TOKEN=$(curl -s -X POST http://localhost:8080/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"student","password":"123456"}' | jq -r '.data.token')

# 2. 查楼层（客户端加载模型用）
curl -s http://localhost:8080/floor/list -H "Authorization: Bearer $TOKEN"

# 3. 查 POI
curl -s http://localhost:8080/poi/list -H "Authorization: Bearer $TOKEN"

# 4. 发起导航
curl -s -X POST http://localhost:8080/nav/start \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"endPoiId":6,"startPoiId":1}'

# 5. 上报信标
curl -s -X POST http://localhost:8080/nav/beacon \
  -H "Authorization: Bearer $TOKEN" -H "Content-Type: application/json" \
  -d '{"navId":1,"signals":[{"mac":"48:87:2D:9E:6B:34","rssi":-68},{"mac":"48:87:2D:9E:6B:35","rssi":-72},{"mac":"48:87:2D:9E:4A:80","rssi":-75}]}'

# 6. 停用 POI（管理员）
curl -s -X DELETE http://localhost:8080/poi/11 -H "Authorization: Bearer $ADMIN_TOKEN"

# 7. 查信标台账（管理员可带 includeDisabled）
curl -s "http://localhost:8080/beacon/list?includeDisabled=true" \
  -H "Authorization: Bearer $ADMIN_TOKEN"

# 8. 新增信标（管理员）
curl -s -X POST http://localhost:8080/beacon/maintain \
  -H "Authorization: Bearer $ADMIN_TOKEN" -H "Content-Type: application/json" \
  -d '{"code":"SL-4-08","mac":"48:87:2D:9E:6B:3A","floorId":1,"x":88.5,"y":2.8,"z":41.0}'

# 9. 停用信标（管理员，返回后 /nav/beacon 解算即不再使用它）
curl -s -X DELETE http://localhost:8080/beacon/8 -H "Authorization: Bearer $ADMIN_TOKEN"
```
