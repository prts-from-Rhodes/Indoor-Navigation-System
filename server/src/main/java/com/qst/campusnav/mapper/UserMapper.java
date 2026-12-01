package com.qst.campusnav.mapper;

import com.baomidou.mybatisplus.core.mapper.BaseMapper;
import com.qst.campusnav.entity.User;
import org.apache.ibatis.annotations.Mapper;
import org.apache.ibatis.annotations.Param;
import org.apache.ibatis.annotations.Select;

/**
 * 用户数据访问。
 * <p>登录与注册查重的条件固定且高频，下沉为具名方法，避免在 Service 里重复拼 QueryWrapper。</p>
 */
@Mapper
public interface UserMapper extends BaseMapper<User> {

    /** 按用户名取用户（登录用）。username 上有唯一索引，最多一条。 */
    @Select("SELECT * FROM t_user WHERE username = #{username} LIMIT 1")
    User selectByUsername(@Param("username") String username);

    /** 用户名是否已存在（注册前置查重）。 */
    @Select("SELECT COUNT(1) FROM t_user WHERE username = #{username}")
    long countByUsername(@Param("username") String username);
}
