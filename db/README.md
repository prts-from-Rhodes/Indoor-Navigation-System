# 数据库脚本

## 文件说明

| 文件 | 作用 |
|---|---|
| `init.sql` | 建库 + 建表完整脚本，同时创建 `campus_nav` 与 `campus_nav_test` |

## 表结构

建表顺序有外键依赖，**不可调整**：

```
t_floor → t_poi / t_beacon → t_user → t_nav_record
```

| 表名 | 说明 | 关键约束 |
|---|---|---|
| `t_floor` | 楼层 | 组合唯一 `(building, floor_no)` |
| `t_poi` | POI 兴趣点 | → `t_floor`，`ON DELETE RESTRICT` |
| `t_beacon` | 蓝牙信标 | `code`、`mac` 各唯一；→ `t_floor` RESTRICT；`CHECK status IN (0,1)` |
| `t_user` | 用户 | `username` 唯一；`CHECK role IN (1,2,3)` |
| `t_nav_record` | 导航记录 | → `t_user` RESTRICT；→ `t_poi` SET NULL；`CHECK status IN (1,2,3)`；索引 `(user_id, status)` |

## 执行

命令行：

```bash
mysql -uroot -p --default-character-set=utf8mb4 < db/init.sql
```

或用 Navicat / DataGrip 打开 `init.sql` 整体运行。

两个库的字符集均为 `utf8mb4`，排序规则 `utf8mb4_general_ci`。

## 注意

- 脚本对每张表先 `DROP` 再 `CREATE`，**重复执行会清空数据**，生产环境勿随意重跑。
- `init.sql` 中两个库的建表段是重复的两份，修改表结构时请同步修改，避免测试库与主库结构漂移。
- `CHECK` 约束需 MySQL **8.0.16 及以上**才真正生效，低版本会静默忽略。
