# 原型归档（Prototype）

这里只放**原型的证据**（截图 + 说明），不放第二份可编译的代码。

## 为什么不维护两个工程

原型存在的意义是"证明设计可行、记录迭代过程"，不是"继续开发"。一旦仓库里有两份能跑的
Unity 工程，就一定会在某次改动后不同步，最后谁也不知道哪份是真的。

因此约定：

| 角色 | 位置 | 说明 |
|---|---|---|
| 正式工程（唯一） | `client/CampusNav` | 所有功能开发、打包、提测都在这里 |
| 原型证据 | `docs/prototype`（本目录） | 只有截图 + 说明，不含代码 |
| 原型冻结版本 | git 标签 `prototype-v1` | 对应提交 `db4579a`，需要回看时 `git checkout prototype-v1` |
| 安装包 | `D:/U_Navigation/build/CampusNav_v1.apk` | 二进制不入库，按需重新打包 |

## 截图

| 文件 | 内容 |
|---|---|
| `白模预览.png` | 由 OSM 建筑轮廓挤出的校园 3D 白模（离线渲染预览） |
| `底图预览_1200.png` | 卫星风离线底图，含楼栋名与道路，用于 2D 地图页 |

## 原型数据来源

- 生成脚本：`D:/U_Navigation/prototype/tools/gen_app_data.py`（OSM/Overpass → 局部米制坐标 → `campus.json` + 底图 PNG）
- 产物已进入正式工程：`client/CampusNav/Assets/Resources/CampusNav/`
  （`campus.json`、`campus_buildings.json`、`map_campus.png`）

## 与正式版的差异

- 原型：脚本在 Unity 外生成数据，只验证"能不能看、能不能点"。
- 正式版：在原型基础上补齐登录、三页 UI、管理后台、A* 路由、RSSI 三边定位、4F/5F 室内娃娃屋、
  室内外显式切换、OrbitCam 自由视角，并修复真机 shader 裁剪问题（`CampusFlat.shader`）。
