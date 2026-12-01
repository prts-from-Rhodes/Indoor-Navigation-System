-- =================================================================
-- 校园室内外一体化导航系统 · 数据库初始化脚本
-- 执行方式：mysql -uroot -p --default-character-set=utf8mb4 < db/init.sql
-- 或直接在 Navicat / DataGrip 中打开本文件整体运行
--
-- 说明：
--   1. 同时创建 campus_nav（主库）与 campus_nav_test（测试库），
--      字符集 utf8mb4，排序规则 utf8mb4_general_ci。
--   2. 建表顺序有外键依赖，不可调整：
--      t_floor → t_poi / t_beacon → t_user → t_nav_record → t_course → t_schedule
--      （t_poi.uploader_id 指向 t_user，其外键在 t_user 建表后 ALTER 补上）
--   3. 字段命名对齐《需求分析与系统设计》3.2.1～3.2.3。
--   4. 脚本会先 DROP 后 CREATE，重复执行会清空数据，勿在生产环境随意重跑。
--   5. 下方两个库的建表段内容必须保持一致，修改时请同步。
-- =================================================================

CREATE DATABASE IF NOT EXISTS `campus_nav` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci;
CREATE DATABASE IF NOT EXISTS `campus_nav_test` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci;

USE `campus_nav`;
-- =====================================================================
-- 校园室内导航系统 · 数据库建表脚本
-- 目标库：campus_nav（库名由执行脚本替换）
-- 字符集：utf8mb4 / 排序规则：utf8mb4_general_ci
-- 建表顺序（有外键依赖，不可调整）：
--   t_floor → t_poi / t_beacon → t_user → t_nav_record → t_course → t_schedule
-- 字段命名对齐《基于Unity3D的校园导航系统需求分析与系统设计》3.2.1～3.2.3：
--   role_type / building_name / floor_num / map_file / mac_address
--   poi_name / poi_type / x_pos / y_pos / uploader_id / audit_status
--   track_points / total_distance
-- 文档只给出层内平面坐标（x_pos、y_pos），实际表额外保留 z_pos 承载高度，
-- 与现场信标台账的 X/Z 平面 + Y 高度保持一致。
-- 环境：MySQL 8.0.16+（CHECK 约束需 8.0.16 起才真正生效）
-- =====================================================================

SET NAMES utf8mb4;
SET FOREIGN_KEY_CHECKS = 0;

DROP TABLE IF EXISTS `t_schedule`;
DROP TABLE IF EXISTS `t_course`;
DROP TABLE IF EXISTS `t_nav_record`;
DROP TABLE IF EXISTS `t_beacon`;
DROP TABLE IF EXISTS `t_poi`;
DROP TABLE IF EXISTS `t_user`;
DROP TABLE IF EXISTS `t_floor`;

SET FOREIGN_KEY_CHECKS = 1;

-- ---------------------------------------------------------------------
-- 1. 楼层表 t_floor
-- ---------------------------------------------------------------------
CREATE TABLE `t_floor` (
  `id`            BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '楼层主键',
  `building_name` VARCHAR(50)     NOT NULL                COMMENT '楼栋名称，如：双理楼、田家炳教学楼',
  `floor_num`     INT             NOT NULL                COMMENT '楼层号，如：4、-1',
  `floor_name`    VARCHAR(50)     NOT NULL                COMMENT '楼层显示名，如：四楼',
  `map_file`      VARCHAR(255)    DEFAULT NULL            COMMENT '该楼层 3D 模型／遥感图资源路径（Addressables 地址）',
  `map_width`     DECIMAL(10,3)   NOT NULL DEFAULT 0.000  COMMENT '地图宽度（米）',
  `map_height`    DECIMAL(10,3)   NOT NULL DEFAULT 0.000  COMMENT '地图高度（米）',
  `created_at`    DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '创建时间',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_building_floor` (`building_name`, `floor_num`)
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '楼层表（楼与层合并建模）';

-- ---------------------------------------------------------------------
-- 2. POI 兴趣点表 t_poi（依赖 t_floor）
--    uploader_id 的外键在 t_user 建表后通过 ALTER 补上（建表顺序不变）
-- ---------------------------------------------------------------------
CREATE TABLE `t_poi` (
  `id`           BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT 'POI 主键',
  `poi_name`     VARCHAR(100)    NOT NULL                COMMENT 'POI 名称',
  `poi_type`     VARCHAR(30)     NOT NULL                COMMENT 'POI 类型：classroom/office/toilet/stairs/exit/canteen 等',
  `floor_id`     BIGINT UNSIGNED NOT NULL                COMMENT '所属楼层',
  `x_pos`        DECIMAL(10,3)   NOT NULL                COMMENT '东向坐标 X（米）',
  `y_pos`        DECIMAL(10,3)   NOT NULL                COMMENT '北向坐标 Y（米）',
  `z_pos`        DECIMAL(10,3)   NOT NULL DEFAULT 0.000  COMMENT '高度坐标 Z（米），层内平面定位为 0',
  `uploader_id`  BIGINT UNSIGNED DEFAULT NULL            COMMENT '录入的管理员（t_user.id）',
  `audit_status` TINYINT         NOT NULL DEFAULT 3      COMMENT '生效状态：3=已生效（对客户端可见），0=已停用',
  `description`  VARCHAR(255)    DEFAULT NULL            COMMENT '描述',
  `created_at`   DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '录入时间',
  PRIMARY KEY (`id`),
  KEY `idx_poi_floor_audit` (`floor_id`, `audit_status`),
  KEY `idx_poi_uploader` (`uploader_id`),
  CONSTRAINT `fk_poi_floor` FOREIGN KEY (`floor_id`) REFERENCES `t_floor` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `ck_poi_audit_status` CHECK (`audit_status` IN (0, 3))
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = 'POI 兴趣点表';

-- ---------------------------------------------------------------------
-- 3. 信标表 t_beacon（依赖 t_floor）
-- ---------------------------------------------------------------------
CREATE TABLE `t_beacon` (
  `id`           BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '信标主键',
  `code`         VARCHAR(20)     NOT NULL                COMMENT '信标编号',
  `mac_address`  CHAR(17)        NOT NULL                COMMENT 'MAC 地址，格式 AA:BB:CC:DD:EE:FF',
  `floor_id`     BIGINT UNSIGNED NOT NULL                COMMENT '所属楼层',
  `x_pos`        DECIMAL(10,3)   NOT NULL                COMMENT '东向坐标 X（米）',
  `y_pos`        DECIMAL(10,3)   NOT NULL                COMMENT '北向坐标 Y（米）',
  `z_pos`        DECIMAL(10,3)   NOT NULL DEFAULT 0.000  COMMENT '高度坐标 Z（米）',
  `status`       TINYINT         NOT NULL DEFAULT 1      COMMENT '状态：0=停用，1=启用',
  `install_date` DATE            DEFAULT NULL            COMMENT '安装日期，可为空',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_beacon_code` (`code`),
  UNIQUE KEY `uk_beacon_mac` (`mac_address`),
  KEY `idx_beacon_floor` (`floor_id`),
  CONSTRAINT `fk_beacon_floor` FOREIGN KEY (`floor_id`) REFERENCES `t_floor` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `ck_beacon_status` CHECK (`status` IN (0, 1))
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '蓝牙信标表';

-- ---------------------------------------------------------------------
-- 4. 用户表 t_user
-- ---------------------------------------------------------------------
CREATE TABLE `t_user` (
  `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '用户主键',
  `username`   VARCHAR(50)     NOT NULL                COMMENT '登录名',
  `password`   VARCHAR(255)    NOT NULL                COMMENT '密码（BCrypt 摘要）',
  `real_name`  VARCHAR(50)     DEFAULT NULL            COMMENT '真实姓名',
  `role_type`  TINYINT         NOT NULL                COMMENT '角色：1=管理员，2=学生，3=老师',
  `created_at` DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '创建时间',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_user_username` (`username`),
  CONSTRAINT `ck_user_role_type` CHECK (`role_type` IN (1, 2, 3))
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '用户表';

-- t_user 建好后补 POI 录入人外键：管理员账号被删除时保留 POI，仅置空
ALTER TABLE `t_poi`
  ADD CONSTRAINT `fk_poi_uploader` FOREIGN KEY (`uploader_id`) REFERENCES `t_user` (`id`)
    ON DELETE SET NULL ON UPDATE CASCADE;

-- ---------------------------------------------------------------------
-- 5. 导航记录表 t_nav_record（依赖 t_user / t_poi）
-- ---------------------------------------------------------------------
CREATE TABLE `t_nav_record` (
  `id`             BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '记录主键',
  `user_id`        BIGINT UNSIGNED NOT NULL                COMMENT '导航用户',
  `start_poi_id`   BIGINT UNSIGNED DEFAULT NULL            COMMENT '起点 POI（可为空，如从任意位置出发）',
  `end_poi_id`     BIGINT UNSIGNED DEFAULT NULL            COMMENT '终点 POI（可为空）',
  `start_x`        DECIMAL(10,3)   DEFAULT NULL            COMMENT '实际起点东向坐标',
  `start_z`        DECIMAL(10,3)   DEFAULT NULL            COMMENT '实际起点北向坐标',
  `start_time`     DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '开始时间',
  `end_time`       DATETIME        DEFAULT NULL            COMMENT '结束时间，未结束为空',
  `status`         TINYINT         NOT NULL                COMMENT '状态：1=进行中，2=已完成，3=已中断',
  `total_distance` DECIMAL(10,2)   DEFAULT NULL            COMMENT '总里程（米），与轨迹同批写入',
  `track_points`   LONGTEXT                                COMMENT '轨迹点 JSON；进行中为空，终态一次性写入',
  `ongoing_user`   BIGINT UNSIGNED GENERATED ALWAYS AS
                   (CASE WHEN `status` = 1 THEN `user_id` ELSE NULL END) STORED
                                                           COMMENT '并发控制用生成列：进行中时等于 user_id，终态为 NULL',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_nav_ongoing_user` (`ongoing_user`),
  KEY `idx_nav_user_status` (`user_id`, `status`),
  KEY `idx_nav_start_poi` (`start_poi_id`),
  KEY `idx_nav_end_poi` (`end_poi_id`),
  -- 生成列 ongoing_user 引用了 user_id，MySQL 不允许该列再挂 ON UPDATE CASCADE，
  -- 因此本外键只保留 ON DELETE RESTRICT（user_id 是主键，本身不会被更新）。
  CONSTRAINT `fk_nav_user` FOREIGN KEY (`user_id`) REFERENCES `t_user` (`id`)
    ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_nav_start_poi` FOREIGN KEY (`start_poi_id`) REFERENCES `t_poi` (`id`)
    ON DELETE SET NULL ON UPDATE CASCADE,
  CONSTRAINT `fk_nav_end_poi` FOREIGN KEY (`end_poi_id`) REFERENCES `t_poi` (`id`)
    ON DELETE SET NULL ON UPDATE CASCADE,
  CONSTRAINT `ck_nav_status` CHECK (`status` IN (1, 2, 3))
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '导航记录表';

-- ---------------------------------------------------------------------
-- 6. 课程表 t_course（UC-5 课表联动）
-- ---------------------------------------------------------------------
CREATE TABLE `t_course` (
  `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '课程主键',
  `code`       VARCHAR(30)     NOT NULL                COMMENT '课程代码',
  `name`       VARCHAR(100)    NOT NULL                COMMENT '课程名称',
  `teacher_id` BIGINT UNSIGNED DEFAULT NULL            COMMENT '授课教师',
  `credit`     DECIMAL(3,1)    DEFAULT NULL            COMMENT '学分',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_course_code` (`code`),
  KEY `idx_course_teacher` (`teacher_id`),
  CONSTRAINT `fk_course_teacher` FOREIGN KEY (`teacher_id`) REFERENCES `t_user` (`id`)
    ON DELETE SET NULL ON UPDATE CASCADE
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '课程表';

-- ---------------------------------------------------------------------
-- 7. 课表 / 排课表 t_schedule（UC-5 课表联动与教室状态判定）
-- ---------------------------------------------------------------------
CREATE TABLE `t_schedule` (
  `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '排课主键',
  `user_id`    BIGINT UNSIGNED NOT NULL                COMMENT '课表所属用户',
  `course_id`  BIGINT UNSIGNED NOT NULL                COMMENT '课程',
  `poi_id`     BIGINT UNSIGNED NOT NULL                COMMENT '上课教室（POI）',
  `week_day`   TINYINT         NOT NULL                COMMENT '星期：1 周一 … 7 周日',
  `start_time` TIME            NOT NULL                COMMENT '开始时间',
  `end_time`   TIME            NOT NULL                COMMENT '结束时间',
  `week_start` INT             NOT NULL DEFAULT 1      COMMENT '起始教学周',
  `week_end`   INT             NOT NULL DEFAULT 18     COMMENT '结束教学周',
  `created_at` DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '创建时间',
  PRIMARY KEY (`id`),
  KEY `idx_schedule_user` (`user_id`, `week_day`),
  KEY `idx_schedule_poi` (`poi_id`, `week_day`, `start_time`),
  CONSTRAINT `fk_schedule_user` FOREIGN KEY (`user_id`) REFERENCES `t_user` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `fk_schedule_course` FOREIGN KEY (`course_id`) REFERENCES `t_course` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `fk_schedule_poi` FOREIGN KEY (`poi_id`) REFERENCES `t_poi` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `ck_schedule_weekday` CHECK (`week_day` BETWEEN 1 AND 7),
  CONSTRAINT `ck_schedule_time` CHECK (`end_time` > `start_time`)
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '课表 / 排课表';


USE `campus_nav_test`;
-- =====================================================================
-- 校园室内导航系统 · 数据库建表脚本
-- 目标库：campus_nav_test（库名由执行脚本替换）
-- 字符集：utf8mb4 / 排序规则：utf8mb4_general_ci
-- 建表顺序（有外键依赖，不可调整）：
--   t_floor → t_poi / t_beacon → t_user → t_nav_record → t_course → t_schedule
-- 字段命名对齐《基于Unity3D的校园导航系统需求分析与系统设计》3.2.1～3.2.3：
--   role_type / building_name / floor_num / map_file / mac_address
--   poi_name / poi_type / x_pos / y_pos / uploader_id / audit_status
--   track_points / total_distance
-- 文档只给出层内平面坐标（x_pos、y_pos），实际表额外保留 z_pos 承载高度，
-- 与现场信标台账的 X/Z 平面 + Y 高度保持一致。
-- 环境：MySQL 8.0.16+（CHECK 约束需 8.0.16 起才真正生效）
-- =====================================================================

SET NAMES utf8mb4;
SET FOREIGN_KEY_CHECKS = 0;

DROP TABLE IF EXISTS `t_schedule`;
DROP TABLE IF EXISTS `t_course`;
DROP TABLE IF EXISTS `t_nav_record`;
DROP TABLE IF EXISTS `t_beacon`;
DROP TABLE IF EXISTS `t_poi`;
DROP TABLE IF EXISTS `t_user`;
DROP TABLE IF EXISTS `t_floor`;

SET FOREIGN_KEY_CHECKS = 1;

-- ---------------------------------------------------------------------
-- 1. 楼层表 t_floor
-- ---------------------------------------------------------------------
CREATE TABLE `t_floor` (
  `id`            BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '楼层主键',
  `building_name` VARCHAR(50)     NOT NULL                COMMENT '楼栋名称，如：双理楼、田家炳教学楼',
  `floor_num`     INT             NOT NULL                COMMENT '楼层号，如：4、-1',
  `floor_name`    VARCHAR(50)     NOT NULL                COMMENT '楼层显示名，如：四楼',
  `map_file`      VARCHAR(255)    DEFAULT NULL            COMMENT '该楼层 3D 模型／遥感图资源路径（Addressables 地址）',
  `map_width`     DECIMAL(10,3)   NOT NULL DEFAULT 0.000  COMMENT '地图宽度（米）',
  `map_height`    DECIMAL(10,3)   NOT NULL DEFAULT 0.000  COMMENT '地图高度（米）',
  `created_at`    DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '创建时间',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_building_floor` (`building_name`, `floor_num`)
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '楼层表（楼与层合并建模）';

-- ---------------------------------------------------------------------
-- 2. POI 兴趣点表 t_poi（依赖 t_floor）
--    uploader_id 的外键在 t_user 建表后通过 ALTER 补上（建表顺序不变）
-- ---------------------------------------------------------------------
CREATE TABLE `t_poi` (
  `id`           BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT 'POI 主键',
  `poi_name`     VARCHAR(100)    NOT NULL                COMMENT 'POI 名称',
  `poi_type`     VARCHAR(30)     NOT NULL                COMMENT 'POI 类型：classroom/office/toilet/stairs/exit/canteen 等',
  `floor_id`     BIGINT UNSIGNED NOT NULL                COMMENT '所属楼层',
  `x_pos`        DECIMAL(10,3)   NOT NULL                COMMENT '东向坐标 X（米）',
  `y_pos`        DECIMAL(10,3)   NOT NULL                COMMENT '北向坐标 Y（米）',
  `z_pos`        DECIMAL(10,3)   NOT NULL DEFAULT 0.000  COMMENT '高度坐标 Z（米），层内平面定位为 0',
  `uploader_id`  BIGINT UNSIGNED DEFAULT NULL            COMMENT '录入的管理员（t_user.id）',
  `audit_status` TINYINT         NOT NULL DEFAULT 3      COMMENT '生效状态：3=已生效（对客户端可见），0=已停用',
  `description`  VARCHAR(255)    DEFAULT NULL            COMMENT '描述',
  `created_at`   DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '录入时间',
  PRIMARY KEY (`id`),
  KEY `idx_poi_floor_audit` (`floor_id`, `audit_status`),
  KEY `idx_poi_uploader` (`uploader_id`),
  CONSTRAINT `fk_poi_floor` FOREIGN KEY (`floor_id`) REFERENCES `t_floor` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `ck_poi_audit_status` CHECK (`audit_status` IN (0, 3))
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = 'POI 兴趣点表';

-- ---------------------------------------------------------------------
-- 3. 信标表 t_beacon（依赖 t_floor）
-- ---------------------------------------------------------------------
CREATE TABLE `t_beacon` (
  `id`           BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '信标主键',
  `code`         VARCHAR(20)     NOT NULL                COMMENT '信标编号',
  `mac_address`  CHAR(17)        NOT NULL                COMMENT 'MAC 地址，格式 AA:BB:CC:DD:EE:FF',
  `floor_id`     BIGINT UNSIGNED NOT NULL                COMMENT '所属楼层',
  `x_pos`        DECIMAL(10,3)   NOT NULL                COMMENT '东向坐标 X（米）',
  `y_pos`        DECIMAL(10,3)   NOT NULL                COMMENT '北向坐标 Y（米）',
  `z_pos`        DECIMAL(10,3)   NOT NULL DEFAULT 0.000  COMMENT '高度坐标 Z（米）',
  `status`       TINYINT         NOT NULL DEFAULT 1      COMMENT '状态：0=停用，1=启用',
  `install_date` DATE            DEFAULT NULL            COMMENT '安装日期，可为空',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_beacon_code` (`code`),
  UNIQUE KEY `uk_beacon_mac` (`mac_address`),
  KEY `idx_beacon_floor` (`floor_id`),
  CONSTRAINT `fk_beacon_floor` FOREIGN KEY (`floor_id`) REFERENCES `t_floor` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `ck_beacon_status` CHECK (`status` IN (0, 1))
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '蓝牙信标表';

-- ---------------------------------------------------------------------
-- 4. 用户表 t_user
-- ---------------------------------------------------------------------
CREATE TABLE `t_user` (
  `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '用户主键',
  `username`   VARCHAR(50)     NOT NULL                COMMENT '登录名',
  `password`   VARCHAR(255)    NOT NULL                COMMENT '密码（BCrypt 摘要）',
  `real_name`  VARCHAR(50)     DEFAULT NULL            COMMENT '真实姓名',
  `role_type`  TINYINT         NOT NULL                COMMENT '角色：1=管理员，2=学生，3=老师',
  `created_at` DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '创建时间',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_user_username` (`username`),
  CONSTRAINT `ck_user_role_type` CHECK (`role_type` IN (1, 2, 3))
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '用户表';

-- t_user 建好后补 POI 录入人外键：管理员账号被删除时保留 POI，仅置空
ALTER TABLE `t_poi`
  ADD CONSTRAINT `fk_poi_uploader` FOREIGN KEY (`uploader_id`) REFERENCES `t_user` (`id`)
    ON DELETE SET NULL ON UPDATE CASCADE;

-- ---------------------------------------------------------------------
-- 5. 导航记录表 t_nav_record（依赖 t_user / t_poi）
-- ---------------------------------------------------------------------
CREATE TABLE `t_nav_record` (
  `id`             BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '记录主键',
  `user_id`        BIGINT UNSIGNED NOT NULL                COMMENT '导航用户',
  `start_poi_id`   BIGINT UNSIGNED DEFAULT NULL            COMMENT '起点 POI（可为空，如从任意位置出发）',
  `end_poi_id`     BIGINT UNSIGNED DEFAULT NULL            COMMENT '终点 POI（可为空）',
  `start_x`        DECIMAL(10,3)   DEFAULT NULL            COMMENT '实际起点东向坐标',
  `start_z`        DECIMAL(10,3)   DEFAULT NULL            COMMENT '实际起点北向坐标',
  `start_time`     DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '开始时间',
  `end_time`       DATETIME        DEFAULT NULL            COMMENT '结束时间，未结束为空',
  `status`         TINYINT         NOT NULL                COMMENT '状态：1=进行中，2=已完成，3=已中断',
  `total_distance` DECIMAL(10,2)   DEFAULT NULL            COMMENT '总里程（米），与轨迹同批写入',
  `track_points`   LONGTEXT                                COMMENT '轨迹点 JSON；进行中为空，终态一次性写入',
  `ongoing_user`   BIGINT UNSIGNED GENERATED ALWAYS AS
                   (CASE WHEN `status` = 1 THEN `user_id` ELSE NULL END) STORED
                                                           COMMENT '并发控制用生成列：进行中时等于 user_id，终态为 NULL',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_nav_ongoing_user` (`ongoing_user`),
  KEY `idx_nav_user_status` (`user_id`, `status`),
  KEY `idx_nav_start_poi` (`start_poi_id`),
  KEY `idx_nav_end_poi` (`end_poi_id`),
  -- 生成列 ongoing_user 引用了 user_id，MySQL 不允许该列再挂 ON UPDATE CASCADE，
  -- 因此本外键只保留 ON DELETE RESTRICT（user_id 是主键，本身不会被更新）。
  CONSTRAINT `fk_nav_user` FOREIGN KEY (`user_id`) REFERENCES `t_user` (`id`)
    ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_nav_start_poi` FOREIGN KEY (`start_poi_id`) REFERENCES `t_poi` (`id`)
    ON DELETE SET NULL ON UPDATE CASCADE,
  CONSTRAINT `fk_nav_end_poi` FOREIGN KEY (`end_poi_id`) REFERENCES `t_poi` (`id`)
    ON DELETE SET NULL ON UPDATE CASCADE,
  CONSTRAINT `ck_nav_status` CHECK (`status` IN (1, 2, 3))
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '导航记录表';

-- ---------------------------------------------------------------------
-- 6. 课程表 t_course（UC-5 课表联动）
-- ---------------------------------------------------------------------
CREATE TABLE `t_course` (
  `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '课程主键',
  `code`       VARCHAR(30)     NOT NULL                COMMENT '课程代码',
  `name`       VARCHAR(100)    NOT NULL                COMMENT '课程名称',
  `teacher_id` BIGINT UNSIGNED DEFAULT NULL            COMMENT '授课教师',
  `credit`     DECIMAL(3,1)    DEFAULT NULL            COMMENT '学分',
  PRIMARY KEY (`id`),
  UNIQUE KEY `uk_course_code` (`code`),
  KEY `idx_course_teacher` (`teacher_id`),
  CONSTRAINT `fk_course_teacher` FOREIGN KEY (`teacher_id`) REFERENCES `t_user` (`id`)
    ON DELETE SET NULL ON UPDATE CASCADE
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '课程表';

-- ---------------------------------------------------------------------
-- 7. 课表 / 排课表 t_schedule（UC-5 课表联动与教室状态判定）
-- ---------------------------------------------------------------------
CREATE TABLE `t_schedule` (
  `id`         BIGINT UNSIGNED NOT NULL AUTO_INCREMENT COMMENT '排课主键',
  `user_id`    BIGINT UNSIGNED NOT NULL                COMMENT '课表所属用户',
  `course_id`  BIGINT UNSIGNED NOT NULL                COMMENT '课程',
  `poi_id`     BIGINT UNSIGNED NOT NULL                COMMENT '上课教室（POI）',
  `week_day`   TINYINT         NOT NULL                COMMENT '星期：1 周一 … 7 周日',
  `start_time` TIME            NOT NULL                COMMENT '开始时间',
  `end_time`   TIME            NOT NULL                COMMENT '结束时间',
  `week_start` INT             NOT NULL DEFAULT 1      COMMENT '起始教学周',
  `week_end`   INT             NOT NULL DEFAULT 18     COMMENT '结束教学周',
  `created_at` DATETIME        NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '创建时间',
  PRIMARY KEY (`id`),
  KEY `idx_schedule_user` (`user_id`, `week_day`),
  KEY `idx_schedule_poi` (`poi_id`, `week_day`, `start_time`),
  CONSTRAINT `fk_schedule_user` FOREIGN KEY (`user_id`) REFERENCES `t_user` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `fk_schedule_course` FOREIGN KEY (`course_id`) REFERENCES `t_course` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `fk_schedule_poi` FOREIGN KEY (`poi_id`) REFERENCES `t_poi` (`id`)
    ON DELETE RESTRICT ON UPDATE CASCADE,
  CONSTRAINT `ck_schedule_weekday` CHECK (`week_day` BETWEEN 1 AND 7),
  CONSTRAINT `ck_schedule_time` CHECK (`end_time` > `start_time`)
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_general_ci
  COMMENT = '课表 / 排课表';


