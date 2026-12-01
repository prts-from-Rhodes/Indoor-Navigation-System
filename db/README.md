# 数据库脚本

## 文件说明

| 文件 | 作用 |
|---|---|
| `init.sql` | 建库 + 建表完整脚本，同时创建 `campus_nav` 与 `campus_nav_test`，每库 7 张表 |

## 表结构

建表顺序有外键依赖，**不可调整**：

```
t_floor → t_poi / t_beacon → t_user → t_nav_record → t_course → t_schedule
```

| 表名 | 说明 | 关键约束 |
|---|---|---|
| `t_floor` | 楼层 | 组合唯一 `(building_name, floor_num)` |
| `t_poi` | POI 兴趣点 | → `t_floor` RESTRICT；→ `t_user(uploader_id)` SET NULL；`CHECK audit_status IN (0,3)` |
| `t_beacon` | 蓝牙信标 | `code`、`mac_address` 各唯一；→ `t_floor` RESTRICT；`CHECK status IN (0,1)` |
| `t_user` | 用户 | `username` 唯一；`CHECK role_type IN (1,2,3)` |
| `t_nav_record` | 导航记录 | → `t_user` RESTRICT；→ `t_poi` SET NULL；`CHECK status IN (1,2,3)`；索引 `(user_id, status)`；**唯一索引 `uk_nav_ongoing_user`（每用户最多一条进行中）** |
| `t_course` | 课程 | `code` 唯一；→ `t_user(teacher_id)` SET NULL |
| `t_schedule` | 课表（用户 × 课程 × 教室） | → `t_user` / `t_course` / `t_poi` 均 RESTRICT；`CHECK week_day BETWEEN 1 AND 7`、`CHECK end_time > start_time`；索引 `(user_id, week_day)`、`(poi_id, week_day, start_time)` |

### 字段命名口径

字段名对齐《需求分析与系统设计》3.2.1～3.2.3。**后端实体用 `@TableField` 做映射，
对外 API 仍用精简字段名**（`name` / `category` / `x` / `y` / `z` / `mileage` / `track` / `role`），
所以改表名不会影响前端。

| 文档字段 | 旧字段（已废弃） | 说明 |
|---|---|---|
| `t_user.role_type` | `role` | 1 管理员 / 2 学生 / 3 老师 |
| `t_floor.building_name` | `building` | 楼栋名 |
| `t_floor.floor_num` | `floor_no` | 楼层号 |
| `t_floor.map_file` | 无 | 3D 模型／遥感图 Addressables 地址 |
| `t_poi.poi_name` | `name` | POI 名称 |
| `t_poi.poi_type` | `category` | POI 类型 |
| `t_poi.x_pos` / `y_pos` | `x` / `z` | 东向 / 北向平面坐标 |
| `t_poi.z_pos` | `y` | 高度（层内平面定位为 0） |
| `t_poi.uploader_id` | 无 | 录入／维护的管理员 |
| `t_poi.audit_status` | 无 | 3 生效 / 0 停用 |
| `t_beacon.mac_address` | `mac` | 信标 MAC |
| `t_beacon.x_pos` / `y_pos` / `z_pos` | `x` / `z` / `y` | 同上，平面对应 |
| `t_nav_record.total_distance` | `mileage` | 总里程（米） |
| `t_nav_record.track_points` | `track` | 轨迹点 JSON |

> 坐标落库口径统一为：`x_pos` 东、`y_pos` 北、`z_pos` 高。接口里的 `y` 是高度、
> `z` 是北向，与库字段名**不是**一一对应，改代码时按实体 getter 走，别按字母猜。

### 并发保护：每用户最多一条进行中导航

业务要求「同一用户不能同时有两条进行中的导航」。应用层的 `select count` 判断在并发下拦不住
（快照读不加锁），所以由数据库兜底：

```sql
`ongoing_user` BIGINT UNSIGNED GENERATED ALWAYS AS
  (CASE WHEN `status` = 1 THEN `user_id` ELSE NULL END) STORED,
UNIQUE KEY `uk_nav_ongoing_user` (`ongoing_user`)
```

- 进行中时 `ongoing_user = user_id`，唯一索引保证每个用户只有一条；
- 迁到终态（2 完成 / 3 中断）后变 `NULL`，而 MySQL 唯一索引允许多个 `NULL`，历史记录不受限制；
- 并发插入时后到的那条会抛 `DuplicateKeyException`，后端转成 `409`。

> 副作用：`fk_nav_user` 的 `ON UPDATE` 只能是 `RESTRICT`——MySQL 不允许被存储生成列引用的列
> 再挂 `ON UPDATE CASCADE`。`user_id` 是主键本身不会被更新，所以没有实际影响。

### 各表字段概要

**`t_floor`**：`id`、`building_name`、`floor_num`、`floor_name`、`map_file`、`map_width`、`map_height`、`created_at`

**`t_poi`**：`id`、`poi_name`、`poi_type`、`floor_id`、`x_pos`、`y_pos`、`z_pos`、`uploader_id`、`audit_status`、`description`、`created_at`

**`t_beacon`**：`id`、`code`、`mac_address`、`floor_id`、`x_pos`、`y_pos`、`z_pos`、`status`、`install_date`

**`t_user`**：`id`、`username`、`password`(BCrypt)、`real_name`、`role_type`、`created_at`

**`t_nav_record`**：`id`、`user_id`、`start_poi_id`、`end_poi_id`、`start_x`、`start_z`、`start_time`、`end_time`、`status`、`total_distance`、`track_points`、`ongoing_user`（生成列）

**`t_course`**：`id`、`code`、`name`、`teacher_id`、`credit`、`created_at`

**`t_schedule`**：`id`、`user_id`、`course_id`、`poi_id`、`week_day`、`start_time`、`end_time`、`week_start`、`week_end`、`created_at`

## 执行

命令行：

```bash
mysql -uroot -p --default-character-set=utf8mb4 < db/init.sql
```

或用 Navicat / DataGrip 打开 `init.sql` 整体运行。

两个库的字符集均为 `utf8mb4`，排序规则 `utf8mb4_general_ci`。

## 演示数据

建表脚本只建结构，不插数据。演示数据由后端启动时 `DataInitializer` 自动写入（库中已有用户则跳过）：

- 用户 3 个：`admin` / `teacher` / `student`，密码均为 `123456`
- 楼层 2 个：双理楼 4 层、5 层
- POI 10 个：每层 3 间教室 + 卫生间 + 楼梯间
- 信标 7 个：来自 `assets/beacon-ledger.xlsx` 现场台账（4 层 3 个、5 层 4 个）
- 课程 3 门、课表 21 条（周一到周日，每天上午 / 下午 / 晚上各一节）

## 注意

- 脚本对每张表先 `DROP` 再 `CREATE`，**重复执行会清空数据**，生产环境勿随意重跑。
- `init.sql` 中两个库的建表段是重复的两份，修改表结构时请同步修改，避免测试库与主库结构漂移。
- `CHECK` 约束需 MySQL **8.0.16 及以上**才真正生效，低版本会静默忽略。
- `t_nav_record.start_poi_id` / `end_poi_id` 因外键为 `SET NULL`，这两个字段必须允许为 `NULL`。
