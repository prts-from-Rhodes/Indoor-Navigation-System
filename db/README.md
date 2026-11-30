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
| `t_floor` | 楼层 | 组合唯一 `(building, floor_no)` |
| `t_poi` | POI 兴趣点 | → `t_floor`，`ON DELETE RESTRICT` |
| `t_beacon` | 蓝牙信标 | `code`、`mac` 各唯一；→ `t_floor` RESTRICT；`CHECK status IN (0,1)` |
| `t_user` | 用户 | `username` 唯一；`CHECK role IN (1,2,3)` |
| `t_nav_record` | 导航记录 | → `t_user` RESTRICT；→ `t_poi` SET NULL；`CHECK status IN (1,2,3)`；索引 `(user_id, status)` |
| `t_course` | 课程 | `code` 唯一；→ `t_user(teacher_id)` SET NULL |
| `t_schedule` | 课表（用户 × 课程 × 教室） | → `t_user` / `t_course` / `t_poi` 均 RESTRICT；`CHECK week_day BETWEEN 1 AND 7`、`CHECK end_time > start_time`；索引 `(user_id, week_day)`、`(poi_id, week_day, start_time)` |

### 各表字段概要

**`t_floor`**：`id`、`building`、`floor_no`、`floor_name`、`map_width`、`map_height`、`created_at`

**`t_poi`**：`id`、`name`、`category`、`floor_id`、`x`、`y`、`z`、`description`

**`t_beacon`**：`id`、`code`、`mac`、`floor_id`、`x`、`y`、`z`、`status`、`install_date`

**`t_user`**：`id`、`username`、`password`(BCrypt)、`real_name`、`role`、`created_at`

**`t_nav_record`**：`id`、`user_id`、`start_poi_id`、`end_poi_id`、`start_x`、`start_z`、`start_time`、`end_time`、`status`、`mileage`、`track`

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
