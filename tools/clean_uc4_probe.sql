-- =====================================================================
-- 清理 UC-4 探针（tools/uc4_probe.py）留下的测试数据
-- 只删带探针标记的记录，不触碰演示数据与真实导航记录。
-- 顺序：先删排课（外键指向课程/POI），再删课程，最后删楼层。
-- 用法：mysql -uroot -p campus_nav < tools/clean_uc4_probe.sql
-- =====================================================================

-- 1. 探针排课：引用了探针课程，或排到探针楼层的教室
DELETE FROM `t_schedule`
 WHERE `course_id` IN (SELECT `id` FROM `t_course` WHERE `code` LIKE 'ZZ9%')
    OR `poi_id` IN (
        SELECT `p`.`id` FROM `t_poi` `p`
          JOIN `t_floor` `f` ON `f`.`id` = `p`.`floor_id`
         WHERE `f`.`building_name` = 'ZZ探针楼'
    );

-- 2. 探针课程
DELETE FROM `t_course` WHERE `code` LIKE 'ZZ9%';

-- 3. 探针楼层（先确认没有 POI/信标引用，否则外键 RESTRICT 会挡下）
DELETE FROM `t_floor` `f`
 WHERE `f`.`building_name` = 'ZZ探针楼'
   AND NOT EXISTS (SELECT 1 FROM `t_poi` `p` WHERE `p`.`floor_id` = `f`.`id`)
   AND NOT EXISTS (SELECT 1 FROM `t_beacon` `b` WHERE `b`.`floor_id` = `f`.`id`);
