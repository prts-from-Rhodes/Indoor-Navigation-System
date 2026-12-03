#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""UC-4「管理地图」写入侧接口专项验证。

覆盖三个补齐的维护接口：
    POST /floor/maintain       楼层 / 地图资源维护
    POST /course/import        课程目录批量导入
    POST /schedule/maintain    排课维护（= 教室状态维护）

验证维度：鉴权、参数边界、唯一性冲突、业务冲突（学生撞课 / 教室撞课）、
写入后读回一致性（楼层进列表、教室状态由空闲转上课）。

脚本只用带标记的测试数据（楼栋名 ZZ探针楼、课程代码 ZZ901/ZZ902），
跑完请用 tools/clean_uc4_probe.sql 清理，不影响演示数据。

用法：
    python tools/uc4_probe.py --base http://127.0.0.1:18080
"""
import argparse
import datetime
import json
import sys
import urllib.error
import urllib.request

OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}))
PASS, FAIL = [], []


def call(base, method, path, token=None, body=None):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(base + path, data=data, method=method)
    req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", "Bearer " + token)
    try:
        with OPENER.open(req, timeout=20) as r:
            return r.status, json.loads(r.read().decode())
    except urllib.error.HTTPError as e:
        raw = e.read().decode()
        try:
            return e.code, json.loads(raw)
        except Exception:
            return e.code, {"msg": raw[:120]}


def check(name, cond, detail=""):
    (PASS if cond else FAIL).append(name)
    print(("  [PASS] " if cond else "  [FAIL] ") + name + (("  → " + detail) if detail and not cond else ""))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default="http://127.0.0.1:8080")
    args = ap.parse_args()
    base = args.base.rstrip("/")

    # ---------- 登录 ----------
    _, r = call(base, "POST", "/auth/login", body={"username": "admin", "password": "123456"})
    admin = r["data"]["token"]
    _, r = call(base, "POST", "/auth/login", body={"username": "student", "password": "123456"})
    stu_token, stu_id = r["data"]["token"], r["data"]["userId"]

    _, r = call(base, "GET", "/poi/list", admin)
    pois = r["data"]
    classrooms = [p for p in pois if p["category"] == "classroom"]
    other = [p for p in pois if p["category"] != "classroom"]
    c1, c2, non_cls = classrooms[0], classrooms[1], other[0]
    print("[INFO] 教室 A=%s(%s)  教室 B=%s(%s)  非教室=%s(%s)"
          % (c1["id"], c1["name"], c2["id"], c2["name"], non_cls["id"], non_cls["name"]))

    # ================= 一、楼层维护 =================
    print("\n=== 一、POST /floor/maintain ===")

    st, b = call(base, "POST", "/floor/maintain", None,
                 {"buildingName": "ZZ探针楼", "floorNum": 99, "floorName": "探针层"})
    check("无 token 拒绝", st == 401, "HTTP %s" % st)

    st, b = call(base, "POST", "/floor/maintain", stu_token,
                 {"buildingName": "ZZ探针楼", "floorNum": 99, "floorName": "探针层"})
    check("学生调用被拒（403）", st == 403, "HTTP %s" % st)

    st, b = call(base, "POST", "/floor/maintain", admin,
                 {"buildingName": "ZZ探针楼", "floorNum": 99, "floorName": "探针层",
                  "mapFile": "Addressables/ZZ99", "mapWidth": 42.5, "mapHeight": 18.0})
    floor_id = (b.get("data") or {}).get("id")
    check("管理员新增楼层成功", st == 200 and floor_id, "HTTP %s %s" % (st, b.get("msg")))

    st, b = call(base, "POST", "/floor/maintain", admin,
                 {"buildingName": "ZZ探针楼", "floorNum": 99, "floorName": "重复层"})
    check("同楼同层号重复被拒（409）", st == 409, "HTTP %s %s" % (st, b.get("msg")))

    st, b = call(base, "POST", "/floor/maintain", admin,
                 {"buildingName": "ZZ探针楼", "floorNum": 200, "floorName": "越界层"})
    check("楼层号越界被拒（400）", st == 400, "HTTP %s" % st)

    st, b = call(base, "POST", "/floor/maintain", admin,
                 {"id": floor_id, "buildingName": "ZZ探针楼", "floorNum": 99,
                  "floorName": "探针层", "mapFile": "Addressables/ZZ99_v2",
                  "mapWidth": 43.0, "mapHeight": 18.0})
    check("修改楼层并换资源路径成功",
          st == 200 and (b.get("data") or {}).get("mapFile") == "Addressables/ZZ99_v2",
          "HTTP %s %s" % (st, b.get("data")))

    st, b = call(base, "GET", "/floor/list?building=ZZ%E6%8E%A2%E9%92%88%E6%A5%BC", admin)
    names = [f["buildingName"] for f in (b.get("data") or [])]
    check("新楼层出现在列表", st == 200 and names == ["ZZ探针楼"], str(names))

    # ================= 二、课程导入 =================
    print("\n=== 二、POST /course/import ===")

    st, b = call(base, "POST", "/course/import", stu_token,
                 {"courses": [{"code": "ZZ901", "name": "探针课一"}]})
    check("学生调用被拒（403）", st == 403, "HTTP %s" % st)

    st, b = call(base, "POST", "/course/import", admin,
                 {"courses": [{"code": "zz901", "name": "探针课一", "credit": 3.0},
                              {"code": "ZZ902", "name": "探针课二", "credit": 2.0}]})
    d = b.get("data") or {}
    check("批量新增 2 门课（代码转大写）",
          st == 200 and d.get("inserted") == 2 and d.get("updated") == 0, str(d))

    st, b = call(base, "POST", "/course/import", admin,
                 {"courses": [{"code": "ZZ901", "name": "探针课一（修订）", "credit": 3.5},
                              {"code": "ZZ902", "name": "探针课二", "credit": 2.0}]})
    d = b.get("data") or {}
    check("重复导入走更新，不产生新记录",
          st == 200 and d.get("inserted") == 0 and d.get("updated") == 2, str(d))
    course_ids = d.get("courseIds") or []
    course_id = course_ids[0] if course_ids else None

    st, b = call(base, "POST", "/course/import", admin,
                 {"courses": [{"code": "ZZ901", "name": "a"}, {"code": "zz901", "name": "b"}]})
    check("批内代码重复被拒（400）", st == 400, "HTTP %s %s" % (st, b.get("msg")))

    st, b = call(base, "POST", "/course/import", admin,
                 {"courses": [{"code": "ZZ903", "name": "c", "teacherId": 999999}]})
    check("教师不存在被拒（400）", st == 400, "HTTP %s %s" % (st, b.get("msg")))

    st, b = call(base, "POST", "/course/import", admin, {"courses": []})
    check("空列表被拒（400）", st == 400, "HTTP %s" % st)

    # ================= 三、排课 / 教室状态维护 =================
    print("\n=== 三、POST /schedule/maintain ===")
    today = datetime.date.today().isoweekday()
    base_body = {"userId": stu_id, "courseId": course_id, "poiId": c1["id"],
                 "weekDay": 7, "startTime": "05:00", "endTime": "05:45",
                 "weekStart": 1, "weekEnd": 18}

    st, b = call(base, "POST", "/schedule/maintain", stu_token, base_body)
    check("学生调用被拒（403）", st == 403, "HTTP %s" % st)

    st, b = call(base, "POST", "/schedule/maintain", admin, base_body)
    sched_id = (b.get("data") or {}).get("id")
    check("新增排课成功（时间接受 HH:mm）",
          st == 200 and sched_id, "HTTP %s %s" % (st, b.get("msg")))

    st, b = call(base, "POST", "/schedule/maintain", admin, base_body)
    check("同教室同时段冲突被拒（409）", st == 409, "HTTP %s %s" % (st, b.get("msg")))

    body2 = dict(base_body)
    body2["poiId"] = c2["id"]
    st, b = call(base, "POST", "/schedule/maintain", admin, body2)
    check("同学生同时段撞课被拒（409）", st == 409, "HTTP %s %s" % (st, b.get("msg")))

    body3 = dict(base_body)
    body3["endTime"] = "04:30"
    st, b = call(base, "POST", "/schedule/maintain", admin, body3)
    check("结束时间早于开始被拒（400）", st == 400, "HTTP %s" % st)

    body4 = dict(base_body)
    body4["poiId"] = non_cls["id"]
    st, b = call(base, "POST", "/schedule/maintain", admin, body4)
    check("非教室 POI 被拒（400）", st == 400, "HTTP %s %s" % (st, b.get("msg")))

    body5 = dict(base_body)
    body5["id"] = sched_id
    body5["endTime"] = "05:30"
    st, b = call(base, "POST", "/schedule/maintain", admin, body5)
    check("修改排课时间段成功（排除自身不误判冲突）",
          st == 200 and (b.get("data") or {}).get("endTime") == "05:30",
          "HTTP %s %s" % (st, b.get("data")))

    # 教室状态联动：给「今天当前时刻」排一节课，看状态是否翻成上课中
    now = datetime.datetime.now()
    st_t = (now - datetime.timedelta(minutes=5)).strftime("%H:%M")
    en_t = (now + datetime.timedelta(minutes=40)).strftime("%H:%M")
    live = {"userId": stu_id, "courseId": course_id, "poiId": c1["id"],
            "weekDay": today, "startTime": st_t, "endTime": en_t}
    st, b = call(base, "POST", "/schedule/maintain", admin, live)
    check("为当前时刻排课成功（用于状态联动）", st == 200, "HTTP %s %s" % (st, b.get("msg")))

    st, b = call(base, "GET", "/schedule/classroom-status?poiId=%d" % c1["id"], admin)
    row = (b.get("data") or [{}])[0]
    check("教室状态由排课实时推导为上课中",
          st == 200 and row.get("status") == "busy",
          "status=%s %s" % (row.get("status"), row.get("msg", "")))

    st, b = call(base, "GET", "/schedule/classroom-status?poiId=%d" % c2["id"], admin)
    row2 = (b.get("data") or [{}])[0]
    check("未排课的教室不误判为上课中", row2.get("status") != "busy", str(row2.get("status")))

    # ---------- 结论 ----------
    print("\n=== 结论 ===")
    print("  PASS=%d  FAIL=%d" % (len(PASS), len(FAIL)))
    for f in FAIL:
        print("  未通过：" + f)
    print("\n[提示] 清理测试数据：mysql < tools/clean_uc4_probe.sql")
    return 0 if not FAIL else 1


if __name__ == "__main__":
    sys.exit(main())
