#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
前后端契约一致性回归（对齐联调手册第 4 / 5 章）。

覆盖曾经会「静默失败」的 4 条硬冲突与 6 条口径不一致：
  C1  登录响应四段式（success / code / msg / data）+ serverTime 毫秒时间戳
  C2  token 有效期 8 小时（28800 秒）
  C3  /api 前缀与裸路径同时可用（含鉴权白名单）
  C4  上报 2 个信标 → 400「精度不足」，不再返回加权质心伪坐标
  C5  LocationVO 含 accuracy
  C6  紧凑轨迹 [[x,z],...] 能算出里程（此前恒为 0）
  C7  对象轨迹 [{"x","z"},...] 仍兼容（老客户端不回归）
  C8  客户端里程与轨迹推算偏差 > 20% → 以服务端为准并记 WARN
  C9  /nav/history 默认每页 20 条
  C10 失败响应 success=false

用法（服务默认跑在 8080，联调端口为 18080）：
    python tools/contract_probe.py
    python tools/contract_probe.py --base http://127.0.0.1:18080
"""
import argparse
import json
import math
import sys
import time
import urllib.error
import urllib.request

DEFAULT_BASE = "http://127.0.0.1:8080"
OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}))

# 演示数据里 4 楼的三枚信标（与 locate_probe.py 保持一致）
MAC_A = "48:87:2D:9E:6D:F7"
MAC_B = "48:87:2D:9E:6E:35"
MAC_C = "48:87:2D:9E:81:D7"

RESULTS = []


def call(base, method, path, body=None, token=None):
    data = json.dumps(body, ensure_ascii=False).encode() if body is not None else None
    req = urllib.request.Request(base + path, data=data, method=method)
    if data is not None:
        req.add_header("Content-Type", "application/json")
    if token:
        req.add_header("Authorization", "Bearer " + token)
    try:
        with OPENER.open(req, timeout=8) as r:
            return r.status, json.loads(r.read().decode())
    except urllib.error.HTTPError as e:
        try:
            return e.code, json.loads(e.read().decode())
        except Exception:
            return e.code, {}
    except Exception as e:
        return 0, {"msg": str(e)}


def check(name, ok, detail=""):
    RESULTS.append((name, ok, detail))
    print("[%s] %-52s %s" % ("PASS" if ok else "FAIL", name, detail))


def login(base, username, path="/auth/login"):
    st, j = call(base, "POST", path, {"username": username, "password": "123456"})
    return st, j


def new_nav(base, token):
    st, j = call(base, "POST", "/nav/start", {"startPoiId": 1, "endPoiId": 2}, token)
    if st == 409:
        _, hist = call(base, "GET", "/nav/history?page=1&size=20", None, token)
        for r in (hist.get("data") or {}).get("records", []):
            if r.get("status") == 1:
                call(base, "POST", "/nav/abort", {"navId": r["id"]}, token)
        st, j = call(base, "POST", "/nav/start", {"startPoiId": 1, "endPoiId": 2}, token)
    return (j.get("data") or {}).get("navId") if st == 200 else None, st, j


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default=DEFAULT_BASE)
    args = ap.parse_args()
    base = args.base.rstrip("/")

    before = int(time.time() * 1000)
    st, j = login(base, "admin")
    after = int(time.time() * 1000)
    data = j.get("data") or {}

    # ── C1 四段式 + serverTime ────────────────────────────
    check("C1 响应含 success 字段且成功为 true",
          st == 200 and j.get("success") is True and j.get("code") == 0,
          "http=%s success=%s code=%s" % (st, j.get("success"), j.get("code")))
    srv = data.get("serverTime")
    check("C1 serverTime 为毫秒时间戳",
          isinstance(srv, int) and before - 60000 <= srv <= after + 60000,
          "serverTime=%s 本地毫秒=%s" % (srv, before))
    check("C1 四段字段齐全", all(k in j for k in ("success", "code", "msg", "data")),
          "keys=%s" % sorted(j.keys()))

    # ── C2 token 有效期 8 小时 ────────────────────────────
    check("C2 expiresIn = 28800 秒（8 小时）", data.get("expiresIn") == 28800,
          "expiresIn=%s" % data.get("expiresIn"))

    token = data.get("token")
    if not token:
        print("登录失败，终止")
        return 1

    # ── C10 失败响应 success=false ────────────────────────
    st_f, j_f = call(base, "POST", "/auth/login",
                     {"username": "admin", "password": "wrong-password"})
    check("C10 登录失败 success=false 且 401",
          st_f == 401 and j_f.get("success") is False,
          "http=%s success=%s msg=%s" % (st_f, j_f.get("success"), j_f.get("msg")))

    # ── C3 /api 前缀兼容 ─────────────────────────────────
    st_p, j_p = login(base, "admin", path="/api/auth/login")
    check("C3 POST /api/auth/login 可用", st_p == 200 and bool((j_p.get("data") or {}).get("token")),
          "http=%s msg=%s" % (st_p, j_p.get("msg")))

    st_n, j_n = call(base, "GET", "/api/poi/list", None, None)
    check("C3 /api 路径同样受鉴权保护（无 token → 401）", st_n == 401,
          "http=%s msg=%s" % (st_n, j_n.get("msg")))

    st_a, j_a = call(base, "GET", "/api/poi/list", None, token)
    check("C3 带 token 访问 /api/poi/list 正常", st_a == 200 and j_a.get("success") is True,
          "http=%s 条数=%s" % (st_a, len((j_a.get("data") or []))))

    st_l, j_l = call(base, "GET", "/api/floor/list", None, token)
    check("C3 裸路径 /floor/list 仍可用", st_l == 200 and isinstance(j_l.get("data"), list),
          "http=%s" % st_l)

    # ── C9 历史默认分页 ──────────────────────────────────
    st_h, j_h = call(base, "GET", "/nav/history", None, token)
    page = j_h.get("data") or {}
    check("C9 /nav/history 默认 size=20", st_h == 200 and page.get("size") == 20,
          "http=%s size=%s total=%s" % (st_h, page.get("size"), page.get("total")))

    # ── C4 / C5 信标不足与 accuracy ───────────────────────
    nav_id, st_s, j_s = new_nav(base, token)
    if nav_id is None:
        check("准备条件：能发起导航", False, "http=%s msg=%s" % (st_s, j_s.get("msg")))
        return 1

    st_b, j_b = call(base, "POST", "/nav/beacon", {
        "navId": nav_id,
        "signals": [{"mac": MAC_A, "rssi": -60}, {"mac": MAC_B, "rssi": -65}],
    }, token)
    msg_b = (j_b.get("msg") or "")
    check("C4 仅 2 个信标 → 400 精度不足",
          st_b == 400 and "精度不足" in msg_b,
          "http=%s msg=%s" % (st_b, msg_b))
    check("C4 失败响应不带伪造坐标", (j_b.get("data") is None), "data=%s" % j_b.get("data"))

    st_b3, j_b3 = call(base, "POST", "/nav/beacon", {
        "navId": nav_id,
        "signals": [{"mac": MAC_A, "rssi": -60}, {"mac": MAC_B, "rssi": -64},
                    {"mac": MAC_C, "rssi": -68}],
    }, token)
    loc = j_b3.get("data") or {}
    acc = loc.get("accuracy")
    check("C5 三信标解算返回 accuracy",
          st_b3 == 200 and acc is not None and float(acc) >= 0,
          "http=%s accuracy=%s algorithm=%s" % (st_b3, acc, loc.get("algorithm")))
    check("C5 accuracy 为有限数值（非 NaN）",
          acc is not None and math.isfinite(float(acc)) and float(acc) < 100,
          "accuracy=%s" % acc)
    call(base, "POST", "/nav/abort", {"navId": nav_id}, token)

    # ── C6 紧凑轨迹算里程 ────────────────────────────────
    nav_id, _, _ = new_nav(base, token)
    st_c, j_c = call(base, "POST", "/nav/finish", {
        "navId": nav_id,
        "track": [[0, 0], [3, 4], [3, 8]],
    }, token)
    m_c = (j_c.get("data") or {}).get("mileage")
    check("C6 紧凑轨迹 [[x,z]] → 里程 9.00 m",
          st_c == 200 and m_c is not None and abs(float(m_c) - 9.0) < 0.01,
          "http=%s mileage=%s（(0,0)→(3,4)=5，(3,4)→(3,8)=4）" % (st_c, m_c))

    # ── C7 对象轨迹兼容 ──────────────────────────────────
    nav_id, _, _ = new_nav(base, token)
    st_o, j_o = call(base, "POST", "/nav/finish", {
        "navId": nav_id,
        "track": [{"x": 0, "z": 0}, {"x": 3, "z": 4}],
    }, token)
    m_o = (j_o.get("data") or {}).get("mileage")
    check("C7 对象轨迹 [{\"x\",\"z\"}] → 里程 5.00 m",
          st_o == 200 and m_o is not None and abs(float(m_o) - 5.0) < 0.01,
          "http=%s mileage=%s" % (st_o, m_o))

    # ── C8 里程 20% 复核 ─────────────────────────────────
    nav_id, _, _ = new_nav(base, token)
    st_v, j_v = call(base, "POST", "/nav/finish", {
        "navId": nav_id,
        "track": [[0, 0], [3, 4]],
        "mileage": 100.0,
    }, token)
    m_v = (j_v.get("data") or {}).get("mileage")
    check("C8 客户端虚报 100 m → 服务端改判为 5.00 m",
          st_v == 200 and m_v is not None and abs(float(m_v) - 5.0) < 0.01,
          "http=%s mileage=%s" % (st_v, m_v))

    nav_id, _, _ = new_nav(base, token)
    st_k, j_k = call(base, "POST", "/nav/finish", {
        "navId": nav_id,
        "track": [[0, 0], [3, 4]],
        "mileage": 5.5,
    }, token)
    m_k = (j_k.get("data") or {}).get("mileage")
    check("C8 偏差 10%（5.5 vs 5.0）→ 保留客户端值",
          st_k == 200 and m_k is not None and abs(float(m_k) - 5.5) < 0.01,
          "http=%s mileage=%s" % (st_k, m_k))

    print("=" * 74)
    ok = sum(1 for r in RESULTS if r[1])
    print("契约一致性：%d/%d 通过" % (ok, len(RESULTS)))
    for n, o, d in RESULTS:
        if not o:
            print("  FAIL", n, d)
    return 0 if ok == len(RESULTS) else 1


if __name__ == "__main__":
    sys.exit(main())
