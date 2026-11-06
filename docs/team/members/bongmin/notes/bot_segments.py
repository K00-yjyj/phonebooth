"""실제 판 로그에서 플레이어 이동 "구간"을 뽑아 봇 목표 선택 학습용 표를 만든다.

구간 = 움직이기 시작해서 1.5초 이상 멈출 때까지(죽음·판 끝 포함). 구간마다
시작 상황(괴물 거리·시야·피격·남은 미션·가까운 미션·부스·동료 거리)과
결과(어디로 갔나: mission/booth/item/companion/escape/killed/room/stay, 평균 속도, 달리기·웅크림 비율)를 남긴다.

사용: python -I bot_segments.py <로그 폴더> [출력 CSV] [--min-version 1.0.9]
"""
import csv
import glob
import gzip
import json
import math
import os
import statistics
import sys
from collections import Counter, defaultdict

ROOT = sys.argv[1]
OUT = sys.argv[2] if len(sys.argv) > 2 and not sys.argv[2].startswith("--") else "segments.csv"
MIN_VERSION = (1, 0, 9)
if "--min-version" in sys.argv:
    MIN_VERSION = tuple(int(x) for x in sys.argv[sys.argv.index("--min-version") + 1].split("."))

WALK = 3.0
RUN = 5.5
MOVE_MIN = 0.5          # 이보다 느리면 멈춘 것으로 본다(m/s)
RUN_MIN = (WALK + RUN) / 2
STOP_SECONDS = 1.5      # 이만큼 멈추면 구간이 끝난다
NEAR_M = 3.0            # 멈춘 곳과 대상이 이 거리 안이면 그 대상에 간 것
EVENT_WINDOW_MS = 5000  # 멈춘 뒤 이 시간 안의 touch·pickup·phone은 그 구간의 목적


def version_tuple(v):
    parts = []
    for p in (v or "0").split("."):
        try:
            parts.append(int(p))
        except ValueError:
            parts.append(0)
    while len(parts) < 3:
        parts.append(0)
    return tuple(parts[:3])


def load(path):
    opener = gzip.open if path.endswith(".gz") else open
    try:
        with opener(path, "rt", encoding="utf-8") as fh:
            lines = [json.loads(l) for l in fh if l.strip()]
    except Exception:
        return None
    if not lines or lines[0].get("type") != "match":
        return None
    return lines


def pos(e):
    return (e["x"] / 100.0, e["y"] / 100.0, e["z"] / 100.0)


def dist(a, b):
    return math.hypot(a[0] - b[0], a[2] - b[2])


def floor_of(p, rooms, floor_height):
    floor = int(round(p[1] / floor_height)) if floor_height else 0
    for r in rooms:
        if r["x0"] <= p[0] * 100 <= r["x1"] and r["z0"] <= p[2] * 100 <= r["z1"] and r.get("floor", 0) == floor:
            return floor, r["name"]
    return floor, None


class Series:
    """시각순 샘플에서 t 직전 샘플을 빠르게 찾는다."""

    def __init__(self, items):
        self.items = items
        self.ts = [i["t"] for i in items]

    def at(self, t):
        import bisect

        i = bisect.bisect_right(self.ts, t) - 1
        return self.items[i] if i >= 0 else None


rows = []
rounds = 0
skipped_no_room = 0

for path in sorted(glob.glob(os.path.join(ROOT, "**", "*.jsonl*"), recursive=True)):
    lines = load(path)
    if not lines:
        continue
    head = lines[0]
    if version_tuple(head.get("version")) < MIN_VERSION or head.get("schema", 0) < 3:
        continue
    samples = defaultdict(list)
    monster = []
    placed = {}
    booths = {}
    rooms = []
    completed_at = {}
    touches = []
    pickups = []
    phones = []
    deaths = {}
    states = []
    seen = defaultdict(list)     # who -> [t]
    chase_on = defaultdict(list)  # who -> [t]
    end = None
    target_missions = 0
    for e in lines[1:]:
        t = e.get("type")
        if t == "pos":
            (monster if e["who"] == "m" else samples[e["who"]]).append(e)
        elif t == "placed":
            placed[e["id"]] = e
        elif t == "booth":
            booths[e["id"]] = e
        elif t == "room":
            # 바닥 높이는 층 번호로 추정(층 간 4 m 가정은 쓰지 않고 floor만 비교)
            rooms.append(e)
        elif t == "mission":
            target_missions = e.get("target", target_missions)
            if "mission" in e:
                completed_at[e["mission"]] = e["t"]
        elif t == "touch":
            touches.append(e)
        elif t == "pickup":
            pickups.append(e)
        elif t == "phone":
            phones.append(e)
        elif t == "death":
            deaths[e["who"]] = e["t"]
        elif t == "seen":
            seen[e["who"]].append(e["t"])
        elif t == "chase":
            chase_on[e["target"]].append(e["t"])
        elif t == "state":
            states.append(e)
        elif t == "end":
            end = e
    if not monster or not samples:
        continue
    rounds += 1
    # 층 높이는 층 번호가 있는 미션·부스 배치의 y로 추정한다(방 줄에는 y가 없다).
    hs = [pos(q)[1] / q["floor"] for q in placed.values() if q.get("floor", 0) > 0]
    floor_height = statistics.median(hs) if hs else 4.0
    mon = Series(monster)
    series = {who: Series(s) for who, s in samples.items()}
    escaped = set(end.get("escaped", [])) if end else set()

    # 미션 위치에 층(y)이 없으면 floor 필드로 구분
    def placed_floor(q):
        return q.get("floor", 0)

    def chase_end_after(t):
        for st in states:
            if st["t"] > t and st["state"] != "Chase":
                return st["t"]
        return None

    for who, s in samples.items():
        if len(s) < 4:
            continue
        # 구간을 강제로 끊는 시각: 추격 시작·끝(도망은 따로 본다), 도착 사건, 죽음
        cuts = set(chase_on[who])
        for c in chase_on[who]:
            ce = chase_end_after(c)
            if ce is not None:
                cuts.add(ce)
        cuts.update(e["t"] for e in touches if e["who"] == who)
        cuts.update(e["t"] for e in pickups if e["who"] == who)
        cuts.update(e["t"] for e in phones if e.get("who") == who and e.get("state") in ("OffHook", "Dialing"))
        if who in deaths:
            cuts.add(deaths[who])
        cuts = sorted(cuts)
        # 구간 자르기
        segs = []
        cur = None
        stop_since = None
        for i in range(1, len(s)):
            a, b = s[i - 1], s[i]
            dt = (b["t"] - a["t"]) / 1000.0
            if dt <= 0:
                continue
            speed = dist(pos(a), pos(b)) / dt
            moving = speed >= MOVE_MIN and b.get("alive", 1) == 1
            cut_here = any(a["t"] < c <= b["t"] for c in cuts)
            if moving:
                if cur is None:
                    cur = {"start": a, "steps": []}
                cur["steps"].append((a, b, dt, speed))
                stop_since = None
            elif cur is not None:
                if stop_since is None:
                    stop_since = b["t"]
                cur["steps"].append((a, b, dt, speed))
                if (b["t"] - stop_since) / 1000.0 >= STOP_SECONDS or b.get("alive", 1) == 0:
                    cur["end"] = b
                    segs.append(cur)
                    cur = None
                    stop_since = None
            if cut_here and cur is not None:
                cur["end"] = b
                segs.append(cur)
                cur = None
                stop_since = None
        if cur is not None:
            cur["end"] = s[-1]
            segs.append(cur)

        for k, seg in enumerate(segs):
            a = seg["start"]
            z = seg["end"]
            t0, t1 = a["t"], z["t"]
            p0, p1 = pos(a), pos(z)
            moving_steps = [st for st in seg["steps"] if st[3] >= MOVE_MIN]
            if not moving_steps:
                continue
            path_len = sum(dist(pos(st[0]), pos(st[1])) for st in moving_steps)
            move_time = sum(st[2] for st in moving_steps)
            if path_len < 2.0:
                continue  # 제자리 흔들림
            run_ratio = sum(st[2] for st in moving_steps if st[3] >= RUN_MIN) / move_time
            crouch_ratio = sum(st[2] for st in moving_steps if st[1].get("crouch", 0)) / move_time
            light_ratio = sum(st[2] for st in moving_steps if st[1].get("light", 0)) / move_time
            mean_speed = path_len / move_time

            # 시작 상황
            m0 = mon.at(t0)
            mon_dist = dist(p0, pos(m0)) if m0 else None
            mon_same_floor = abs(pos(m0)[1] - p0[1]) < 2.5 if m0 else None
            last_seen = max([x for x in seen[who] if x <= t0], default=None)
            since_seen = (t0 - last_seen) / 1000.0 if last_seen is not None else None
            chased_now = any(t0 - 2000 <= c <= t0 + 2000 for c in chase_on[who])
            last_chase = max([c for c in chase_on[who] if c <= t0], default=None)
            since_chase = (t0 - last_chase) / 1000.0 if last_chase is not None else None
            remaining = [q for q in placed.values() if completed_at.get(q["id"], 10**12) > t0]
            rem_d = sorted(((dist(p0, pos(q)), q) for q in remaining), key=lambda x: x[0])
            nearest_mission_d = rem_d[0][0] if rem_d else None
            nearest_mission_same_floor = (abs(pos(rem_d[0][1])[1] - p0[1]) < 2.5) if rem_d else None
            booth_d = min((dist(p0, pos(b)) for b in booths.values()), default=None)
            mates = []
            for other, os_ in series.items():
                if other == who:
                    continue
                so = os_.at(t0)
                if so and so.get("alive", 1) == 1:
                    mates.append(dist(p0, pos(so)))
            mate_d = min(mates) if mates else None

            # 결과(목적지)
            label = "stay"
            target_id = ""
            win = (t1 - 1000, t1 + EVENT_WINDOW_MS)
            hit_touch = [e for e in touches if e["who"] == who and win[0] <= e["t"] <= win[1]]
            hit_pick = [e for e in pickups if e["who"] == who and win[0] <= e["t"] <= win[1]]
            hit_phone = [e for e in phones if e.get("who") == who and win[0] <= e["t"] <= win[1]]
            if who in deaths and t1 - 1000 <= deaths[who] <= t1 + 1000:
                label = "killed"
            elif hit_touch:
                label, target_id = "mission", hit_touch[0]["mission"]
            elif hit_phone or z.get("booth", 0):
                label = "booth"
            elif hit_pick:
                label, target_id = "item", hit_pick[0]["item"]
            elif who in escaped and k == len(segs) - 1:
                label = "escape"
            else:
                near_q = [q for q in remaining if dist(p1, pos(q)) <= NEAR_M]
                near_b = [b for b in booths.values() if dist(p1, pos(b)) <= NEAR_M]
                mate_near = any(
                    (os_.at(t1) and dist(p1, pos(os_.at(t1))) <= NEAR_M) for o, os_ in series.items() if o != who
                )
                if near_q:
                    label, target_id = "mission", near_q[0]["id"]
                elif near_b:
                    label = "booth"
                elif mate_near:
                    label = "companion"
                else:
                    f0, r0 = floor_of(p0, rooms, floor_height)
                    f1, r1 = floor_of(p1, rooms, floor_height)
                    label = "room" if (r0 != r1 or f0 != f1) else "stay"
            went_nearest = ""
            if label == "mission" and rem_d:
                went_nearest = int(target_id == rem_d[0][1]["id"])

            rows.append(
                {
                    "file": os.path.basename(path),
                    "players": head.get("players"),
                    "difficulty": head.get("difficulty"),
                    "who": who,
                    "t0": t0,
                    "dur": round(t1 - t0) / 1000.0,
                    "path_m": round(path_len, 1),
                    "mean_speed": round(mean_speed, 2),
                    "run_ratio": round(run_ratio, 2),
                    "crouch_ratio": round(crouch_ratio, 2),
                    "light_ratio": round(light_ratio, 2),
                    "mon_dist": None if mon_dist is None else round(mon_dist, 1),
                    "mon_same_floor": mon_same_floor,
                    "mon_state": m0.get("state") if m0 else None,
                    "chased_now": int(chased_now),
                    "since_chase": None if since_chase is None else round(since_chase, 1),
                    "since_seen": None if since_seen is None else round(since_seen, 1),
                    "hits": a.get("hits", 0),
                    "bat": a.get("bat", 0),
                    "charge": a.get("charge", 0),
                    "missions_left": len(remaining),
                    "missions_target": target_missions,
                    "nearest_mission_d": None if nearest_mission_d is None else round(nearest_mission_d, 1),
                    "nearest_mission_same_floor": nearest_mission_same_floor,
                    "booth_d": None if booth_d is None else round(booth_d, 1),
                    "mate_d": None if mate_d is None else round(mate_d, 1),
                    "label": label,
                    "target": target_id,
                    "went_nearest": went_nearest,
                }
            )

if not rows:
    print("구간 없음")
    sys.exit(1)

with open(OUT, "w", newline="", encoding="utf-8") as fh:
    w = csv.DictWriter(fh, fieldnames=list(rows[0].keys()))
    w.writeheader()
    w.writerows(rows)

# 요약(콘솔이 cp949면 깨지므로 파일로도 남긴다)
summary_path = os.path.splitext(OUT)[0] + "_summary.md"
_out = open(summary_path, "w", encoding="utf-8")
_print = print


def print(*args, **kw):
    _print(*args, **kw)
    _print(*args, file=_out, **kw)


def med(xs):
    xs = [x for x in xs if x is not None]
    return statistics.median(xs) if xs else None


labels = Counter(r["label"] for r in rows)
print(f"판 {rounds}개, 구간 {len(rows)}개 → {OUT}\n")
print("| 목적지 | 구간 수 | 비율 | 길이 중앙값 | 시간 중앙값 | 평균 속도 | 달리기 비율 | 웅크림 비율 |")
print("| --- | --- | --- | --- | --- | --- | --- | --- |")
for lab, n in labels.most_common():
    rs = [r for r in rows if r["label"] == lab]
    print(
        f"| {lab} | {n} | {100 * n / len(rows):.0f}% | {med([r['path_m'] for r in rs]):.1f} m | {med([r['dur'] for r in rs]):.1f} s"
        f" | {med([r['mean_speed'] for r in rs]):.2f} m/s | {100 * med([r['run_ratio'] for r in rs]):.0f}% | {100 * med([r['crouch_ratio'] for r in rs]):.0f}% |"
    )

mission_rows = [r for r in rows if r["went_nearest"] != ""]
if mission_rows:
    print(f"\n미션으로 간 구간 중 가장 가까운 미완료 미션을 고른 비율: {100 * sum(r['went_nearest'] for r in mission_rows) / len(mission_rows):.0f}% (n={len(mission_rows)})")

chased = [r for r in rows if r["chased_now"]]
calm = [r for r in rows if not r["chased_now"]]
print(f"추격 중 시작한 구간 {len(chased)}개: 달리기 비율 중앙값 {100 * med([r['run_ratio'] for r in chased]):.0f}%, 목적지 {Counter(r['label'] for r in chased).most_common(4)}")
print(f"평상시 구간 {len(calm)}개: 달리기 비율 중앙값 {100 * med([r['run_ratio'] for r in calm]):.0f}%, 목적지 {Counter(r['label'] for r in calm).most_common(4)}")

near = [r for r in calm if r["mon_dist"] is not None and r["mon_dist"] <= 15]
far = [r for r in calm if r["mon_dist"] is not None and r["mon_dist"] > 15]
print(f"평상시 괴물 15 m 안 {len(near)}개: 웅크림 {100 * med([r['crouch_ratio'] for r in near]) if near else 0:.0f}%, 밖 {len(far)}개: 웅크림 {100 * med([r['crouch_ratio'] for r in far]) if far else 0:.0f}%")
