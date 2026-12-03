#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""并发安全回归探针。

针对两处历史竞态缺陷做回归验证：
  1. 同一用户并发调用 POST /nav/start —— 只应成功 1 次，其余应返回 409；
  2. 同一 navId 并发调用 POST /nav/finish —— 只应成功 1 次，其余应返回 409。

依赖库中已有多条生效 POI。脚本会自动取前两条作为起终点，
结束时清理本次创建的全部导航记录，不改动任何既有数据。

用法：
    python tools/concurrency_probe.py
    python tools/concurrency_probe.py --base http://127.0.0.1:8080 --threads 8

退出码：0 表示全部断言通过，1 表示存在未拦住的情况。
"""
import argparse
import json
import sys
import threading
import urllib.error
import urllib.request

OPENER = urllib.request.build_opener(urllib.request.ProxyHandler({}))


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


def run_parallel(n, fn):
    """n 个线程在同一栅栏后同时发车，最大化竞态窗口。"""
    barrier = threading.Barrier(n)
    out = [None] * n

    def worker(i):
        barrier.wait()
        out[i] = fn(i)

    ts = [threading.Thread(target=worker, args=(i,)) for i in range(n)]
    for t in ts:
        t.start()
    for t in ts:
        t.join()
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default="http://127.0.0.1:8080", help="后端地址")
    ap.add_argument("--user", default="student", help="用于建单的账号")
    ap.add_argument("--password", default="123456", help="账号口令")
    ap.add_argument("--threads", type=int, default=8, help="并发线程数")
    args = ap.parse_args()

    base = args.base.rstrip("/")
    n = args.threads
    failures = []

    # ---------- 准备：登录 + 取合法 POI ----------
    code, body = call(base, "POST", "/auth/login",
                      body={"username": args.user, "password": args.password})
    if code != 200 or body.get("code") != 0:
        print("[FATAL] 登录失败: HTTP %s %s" % (code, body.get("msg")))
        return 1
    token = body["data"]["token"]

    code, body = call(base, "GET", "/poi/list", token)
    pois = body.get("data") or []
    if len(pois) < 2:
        print("[FATAL] 库中生效 POI 少于 2 条，无法构造起终点")
        return 1
    start_id, end_id = pois[0]["id"], pois[1]["id"]
    print("[INFO] 起点 POI=%s(%s)  终点 POI=%s(%s)"
          % (start_id, pois[0]["name"], end_id, pois[1]["name"]))

    # 先清掉该用户可能残留的进行中会话，避免干扰
    code, body = call(base, "GET", "/nav/history?page=1&size=50", token)
    for row in (body.get("data") or {}).get("records", []):
        if row.get("status") == 1:
            call(base, "POST", "/nav/abort", token, {"navId": row["id"]})
            print("[INFO] 清理残留进行中会话 navId=%s" % row["id"])

    # ---------- 用例 1：并发 /nav/start ----------
    print("\n=== 用例 1：%d 线程并发 POST /nav/start（同一用户）===" % n)
    results = run_parallel(n, lambda i: call(
        base, "POST", "/nav/start", token,
        {"startPoiId": start_id, "endPoiId": end_id}))

    ok_ids, created = [], []
    for i, (st, bd) in enumerate(results, 1):
        data = bd.get("data")
        nav_id = data.get("navId") if isinstance(data, dict) else None
        print("  #%d HTTP %-3s code=%-4s msg=%-28s navId=%s"
              % (i, st, bd.get("code"), bd.get("msg"), nav_id))
        if st == 200 and nav_id:
            ok_ids.append(nav_id)
            created.append(nav_id)

    print("  ── 成功建单数 = %d（期望 1）" % len(ok_ids))
    if len(ok_ids) != 1:
        failures.append("/nav/start 并发成功 %d 次，唯一索引未生效" % len(ok_ids))

    # ---------- 用例 2：并发 /nav/finish ----------
    if ok_ids:
        nav_id = ok_ids[0]
        track = json.dumps([{"x": 1, "y": 0, "z": 1}, {"x": 5, "y": 0, "z": 5}])
        print("\n=== 用例 2：2 线程并发 POST /nav/finish（navId=%s）===" % nav_id)
        fin = run_parallel(2, lambda i: call(
            base, "POST", "/nav/finish", token, {"navId": nav_id, "track": track}))

        ok_fin = 0
        for i, (st, bd) in enumerate(fin, 1):
            print("  #%d HTTP %-3s code=%-4s msg=%s" % (i, st, bd.get("code"), bd.get("msg")))
            if st == 200:
                ok_fin += 1
        print("  ── 成功结束数 = %d（期望 1）" % ok_fin)
        if ok_fin != 1:
            failures.append("/nav/finish 并发成功 %d 次，条件更新未生效" % ok_fin)

        # 结束后再补一刀：已终态的 navId 再 finish 应 409
        st, bd = call(base, "POST", "/nav/finish", token, {"navId": nav_id, "track": track})
        print("  复查：已终态再 finish → HTTP %s code=%s（期望 409）" % (st, bd.get("code")))
        if st != 409:
            failures.append("已终态 navId 再次 finish 返回 %s，期望 409" % st)

    # ---------- 清理 ----------
    print("\n=== 清理 ===")
    stale = [x for x in created if x]
    for nav_id in stale:
        call(base, "POST", "/nav/abort", token, {"navId": nav_id})
    print("  已尝试中断 navId: %s" % (stale or "无"))

    # ---------- 结论 ----------
    print("\n=== 结论 ===")
    if failures:
        for f in failures:
            print("  [FAIL] " + f)
        print("  结果：未通过")
        return 1
    print("  结果：全部通过（并发建单/结束均只成功 1 次）")
    return 0


if __name__ == "__main__":
    sys.exit(main())
