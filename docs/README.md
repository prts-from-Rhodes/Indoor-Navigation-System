# docs 目录说明

本目录存放需求、设计与接口契约文档。**代码实现以本目录文档为准**，
文档与代码不一致时按"先改文档再改代码"的顺序收敛。

## 接口与契约

| 文件 | 说明 |
| --- | --- |
| `API.md` | 人读版接口契约（v1.4 / 对应设计文档 v5 口径），联调直接看这份 |
| `openapi.yaml` | OpenAPI 3.0.3（v1.4.0），可导入 Postman / Swagger UI 生成调试页 |

## 工具

| 文件 | 说明 |
| --- | --- |
| `../tools/calibrate_rssi.py` | RSSI 现场标定：距离-RSSI 实测数据线性回归出 `p0` / `n`，输出可直接粘贴进 `application.yml` 的配置。用法见脚本头注释 |
| `../tools/concurrency_probe.py` | 并发安全回归：同一用户并发 `/nav/start`、同一 `navId` 并发 `/nav/finish`，断言两处均只成功 1 次、其余 409。`--base` 指定后端地址（默认 8080） |
| `../tools/uc4_probe.py` | uc-4 写入侧回归：`/floor/maintain`、`/course/import`、`/schedule/maintain` 共 23 条断言（鉴权、边界、唯一性、撞课冲突、状态联动） |
| `../tools/clean_uc4_probe.sql` | 清理 uc-4 探针数据（按 `ZZ探针楼` / `ZZ9xx` 标记删，不碰演示数据） |

## 需求与设计

| 文件 | 说明 |
| --- | --- |
| `基于U3d的校园导航选题报告终版.docx` | 选题报告，确定业务范围与分工 |
| `基于U3d的校园导航项目开发计划书.docx` | 里程碑与排期 |
| `基于U3d的校园导航系统_需求分析与系统设计_v2.docx` | 需求分析与系统设计（内部版本 v5，含图 3-1 ~ 3-4） |
| `需求符合性核对.md` | 后端对设计文档 v5 的逐条核对结果与缺口清单 |

## 图表源文件

| 文件 | 说明 |
| --- | --- |
| `diagrams/包图-uc1-uc2.drawio` | 服务端分层包图（仅 uc-1 实时定位 / uc-2 发起导航链路），draw.io 可直接编辑 |
| `diagrams/包图-uc1-uc2.png` | 上面 draw.io 的导出预览图 |
| `diagrams/设计类图-uc1-uc2.drawio` | 设计类图（三段式 + 可见性 + 关联/依赖），10 个类，同上两条链路 |
| `diagrams/设计类图-uc1-uc2.png` | 上面 draw.io 的导出预览图 |
| `diagrams/交互图-uc1-uc2.drawio` | 交互模型 4 页：uc-2 顺序图／通信图、uc-1 顺序图／通信图 |
| `diagrams/顺序图-uc2-发起导航.png` | uc-2 发起导航顺序图（6 对象、12 条消息） |
| `diagrams/通信图-uc2-发起导航.png` | uc-2 发起导航通信图（嵌套序号 1 → 1.5） |
| `diagrams/顺序图-uc1-实时定位.png` | uc-1 BLE 实时定位顺序图（6 对象、11 条消息） |
| `diagrams/通信图-uc1-实时定位.png` | uc-1 BLE 实时定位通信图（嵌套序号 1 → 1.3.2） |

## 字段口径提醒

数据库字段按设计文档命名（`poi_name`、`x_pos`、`role_type` 等），
对外 JSON 字段按 `API.md` 保持短名（`name`、`x`、`role` 等）。
实体上用 `@TableField` 做映射，**不要为了对齐 JSON 去改数据库列名**。
