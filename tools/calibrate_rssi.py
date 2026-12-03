#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
RSSI 现场标定工具 —— 用实测数据线性回归出对数距离路径损耗模型的 p0 / n。

参考：megagao/IndoorPos README「3.1 建模与测量终端到基站的距离」
  RSSI(d) = p0 - 10 * n * log10(d)

令 x = log10(d), y = 该距离上多次采样的 RSSI 均值，做最小二乘线性回归
  y = a + b * x   ⇒   p0 = a,  n = -b / 10

实测建议（与开源项目一致）：
  - 信标固定后，0.2 m 为间隔，在 0.2 ~ 14 m 内布 70 个测量点；
  - 每点连续收 100 个数据包，取平均 RSSI；
  - 超过 14 m 后 RSSI 趋于平缓、不再符合衰减规律，应剔除。

输入 CSV 两种格式都支持：
  1) 两列  distance,rssi        同一距离可出现多行（工具自动分组求均值）
  2) 多列  distance,rssi1,rssi2,...  每行是一个测量点的多次采样

用法：
  python tools/calibrate_rssi.py samples.csv
  python tools/calibrate_rssi.py samples.csv --max-distance 14 --min-distance 0.2
  python tools/calibrate_rssi.py --gen-template sample_template.csv   # 生成采集模板

输出可直接粘贴进 server/src/main/resources/application.yml。
"""
from __future__ import annotations

import argparse
import csv
import math
import sys
from collections import defaultdict


def read_samples(path: str):
    """返回 [(distance, [rssi...]), ...]，自动兼容两列/多列格式。"""
    rows = []
    with open(path, "r", encoding="utf-8-sig", newline="") as f:
        reader = csv.reader(f)
        header = next(reader, None)
        # 跳过表头（首格非数字）
        if header and header and not _is_float(header[0]):
            pass
        else:
            rows.append(_parse_row(header))
        for raw in reader:
            if not raw or all(not c.strip() for c in raw):
                continue
            rows.append(_parse_row(raw))
    return rows


def _is_float(s: str) -> bool:
    try:
        float(s)
        return True
    except (ValueError, TypeError):
        return False


def _parse_row(raw):
    d = float(raw[0])
    vals = []
    for c in raw[1:]:
        c = c.strip()
        if c:
            vals.append(float(c))
    return d, vals


def linregress(points):
    """对 (x, y) 做最小二乘，返回 (a, b, r2)。"""
    n = len(points)
    if n < 2:
        raise ValueError("有效测量点不足 2 个，无法做线性回归")
    sx = sum(p[0] for p in points)
    sy = sum(p[1] for p in points)
    sxx = sum(p[0] * p[0] for p in points)
    sxy = sum(p[0] * p[1] for p in points)
    den = n * sxx - sx * sx
    if abs(den) < 1e-12:
        raise ValueError("测量点距离完全相同（x 方差为 0），无法回归")
    b = (n * sxy - sx * sy) / den
    a = (sy - b * sx) / n
    syy = sum(p[1] * p[1] for p in points)
    sst = syy - sy * sy / n
    sse = sum((p[1] - (a + b * p[0])) ** 2 for p in points)
    r2 = 1 - sse / sst if sst > 1e-12 else float("nan")
    return a, b, r2


def calibrate(rows, min_distance, max_distance):
    grouped = defaultdict(list)
    skipped = 0
    for d, vals in rows:
        if d < min_distance or d > max_distance or d <= 0:
            skipped += 1
            continue
        for v in vals:
            if -120 <= v <= 0:
                grouped[d].append(v)
    points = []
    for d in sorted(grouped):
        pts = grouped[d]
        avg = sum(pts) / len(pts)
        points.append((math.log10(d), avg))
    return points, grouped, skipped


def gen_template(path):
    """生成 0.2~14 m、间隔 0.2 m 的采集模板（RSSI 列留空）。"""
    with open(path, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(["distance", "rssi1", "rssi2", "rssi3", "rssi4", "rssi5"])
        for i in range(1, 71):
            w.writerow([round(i * 0.2, 1), "", "", "", "", ""])
    print("已生成采集模板：%s（70 个测量点，0.2~14 m，每点填多次采样 RSSI）" % path)


def main():
    ap = argparse.ArgumentParser(description="RSSI 路径损耗模型标定（线性回归求 p0 / n）")
    ap.add_argument("csv", nargs="?", help="实测 CSV 文件")
    ap.add_argument("--min-distance", type=float, default=0.2, help="最小有效距离（默认 0.2 m）")
    ap.add_argument("--max-distance", type=float, default=14.0, help="最大有效距离（默认 14 m，超出剔除）")
    ap.add_argument("--gen-template", metavar="PATH", help="生成空白采集模板并退出")
    args = ap.parse_args()

    if args.gen_template:
        gen_template(args.gen_template)
        return 0
    if not args.csv:
        ap.error("请提供实测 CSV，或用 --gen-template 生成模板")

    rows = read_samples(args.csv)
    points, grouped, skipped = calibrate(rows, args.min_distance, args.max_distance)
    if len(points) < 2:
        print("错误：有效测量点不足 2 个（读取 %d 行，剔除 %d 行）" % (len(rows), skipped))
        return 1

    a, b, r2 = linregress(points)
    p0 = a
    n = -b / 10.0

    print("=" * 68)
    print("RSSI 现场标定结果（对数距离路径损耗模型）")
    print("=" * 68)
    print("数据文件        : %s" % args.csv)
    print("有效距离区间    : %.1f ~ %.1f m（剔除 %d 行）" % (
        args.min_distance, args.max_distance, skipped))
    print("有效测量点      : %d 个" % len(points))
    print("采样样本总数    : %d 个" % sum(len(v) for v in grouped.values()))
    print("-" * 68)
    print("回归式          : RSSI(d) = %.2f - %.2f * log10(d)" % (a, -b))
    print("参考 RSSI p0    : %.2f dBm       （1 米处）" % p0)
    print("路径损耗指数 n  : %.3f" % n)
    print("拟合优度 R²     : %.4f" % r2)
    print("-" * 68)
    print("请粘贴到 server/src/main/resources/application.yml：")
    print()
    print("  locate:")
    print("    rssi-at-1m: %.1f" % round(p0, 1))
    print("    path-loss-exponent: %.2f" % round(n, 2))
    print()
    if r2 < 0.8:
        print("提示：R² 偏低，检查是否有遮挡、信标方向不一致或距离记录错误。")
    if n < 1.0 or n > 5.0:
        print("提示：n 通常在 1.5~4.0（障碍物越多越大），结果异常请复核实测数据。")
    print("=" * 68)
    return 0


if __name__ == "__main__":
    sys.exit(main())
