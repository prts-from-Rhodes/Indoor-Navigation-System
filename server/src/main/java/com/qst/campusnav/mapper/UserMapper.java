package com.qst.campusnav.mapper;

import com.qst.campusnav.entity.User;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;

import java.util.Collection;
import java.util.List;

/**
 * 用户数据访问。
 *
 * <p>SQL 全部写在 {@code resources/mapper/UserMapper.xml}，接口只留方法签名。
 * 不使用 BaseMapper：增删改查都是显式声明的语句，改 SQL 不用重编译 Java。</p>
 *
 * <p>登录与注册查重的条件固定且高频，下沉为具名方法，避免在 Service 里重复拼条件。</p>
 */
@Mapper
public interface UserMapper {

    /** 按用户名取用户（登录用）。username 上有唯一索引，最多一条。 */
    User selectByUsername(@Param("username") String username);

    /** 用户名是否已存在（注册前置查重）。 */
    long countByUsername(@Param("username") String username);

    /** 全表用户数，仅用于启动时判断演示数据是否已初始化。 */
    long countAll();

    /** 按主键取用户。 */
    User selectById(@Param("id") Long id);

    /** 按主键集合批量取用户，供课表装配教师姓名时一次取回，避免逐条回查。 */
    List<User> selectByIds(@Param("ids") Collection<Long> ids);

    /** 新增用户，回填自增主键（keyProperty）。 */
    int insert(User user);

    /** 按主键更新非空字段。 */
    int updateById(User user);
}
