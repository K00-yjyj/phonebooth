"""1.0.9 실제 판 로그에서 플레이어 행동 수치를 뽑아 PlayerBotSettings와 비교한다.

사용: python -I bot_compare.py <로그 폴더> [--min-version 1.0.9]
"""
import glob
import gzip
import json
import math
import os
import statistics
import sys
from collections import defaultdict

ROOT = sys.argv[1]
MIN_VERSION = (1, 0, 9)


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


def dist2d(a, b):
    return math.hypot(a[0] - b[0], a[1] - b[1])


def med(xs):
    xs = [x for x in xs if x is not None]
    return statistics.median(xs) if xs else None


def mean(xs):
    xs = [x for x in xs if x is not None]
    return sum(xs) / len(xs) if xs else None


def fmt(x, unit="", digits=1):
    return "-" if x is None else f"{x:.{digits}f}{unit}"


# 수집 버킷
run_fraction = []            # 움직일 때 달리는 비율(플레이어-판)
crouch_near = []             # 괴물 15 m 안에서 웅크린 샘플 비율
crouch_far = []
chase_dist = []              # 추격 시작 때 괴물 거리
chase_peak_speed = []        # 추격 뒤 3초 최고 속도
flee_seconds = []            # 추격 뒤 멈출 때까지 시간
hide_after_chase = []        # 추격 뒤 20초 안 부스 진입 여부
hide_seconds = []            # 부스 머문 시간(추격 뒤)
rest_seconds = []            # 추격 끝 → 다음 미션 touch
work_seconds = defaultdict(list)   # kind -> first touch → complete
fails = defaultdict(int)
completes = defaultdict(int)
nearest_rate = []            # touch한 미션이 가장 가까운 미완료 미션이었나
same_floor_rate = []
reload_charge = []           # 배터리 교체 순간 잔량
pickups_per10 = defaultdict(list)
heal_delay = []              # hit → heal
calls_per_round = []
linger_seconds = []          # 완료 → 5 m 이탈
talk_fraction = []
voice_fraction = []
light_fraction = []
rounds = 0
players_total = 0

for path in sorted(glob.glob(os.path.join(ROOT, "**", "*.jsonl*"), recursive=True)):
    lines = load(path)
    if not lines:
        continue
    head = lines[0]
    if version_tuple(head.get("version")) < MIN_VERSION or head.get("schema", 0) < 3:
        continue
    rounds += 1
    # 플레이어별 샘플
    samples = defaultdict(list)
    monster = []
    placed = {}
    completed_at = {}
    mission_by = {}
    first_touch = defaultdict(dict)   # mission -> who -> t
    events = []
    for e in lines[1:]:
        t = e.get("type")
        if t == "pos":
            if e["who"] == "m":
                monster.append(e)
            else:
                samples[e["who"]].append(e)
        elif t == "placed":
            placed[e["id"]] = e
        elif t == "mission" and "mission" in e:
            completed_at[e["mission"]] = e["t"]
            mission_by[e["mission"]] = e.get("by", [])
        elif t == "touch":
            first_touch[e["mission"]].setdefault(e["who"], e["t"])
        else:
            events.append(e)
    if not monster:
        continue
    mt = [m["t"] for m in monster]

    def monster_at(t):
        # 이진 탐색 없이 선형(판당 수천 개라 충분)
        best = None
        for m in monster:
            if m["t"] > t:
                break
            best = m
        return best

    def sample_at(who, t):
        best = None
        for s in samples[who]:
            if s["t"] > t:
                break
            best = s
        return best

    # 괴물 상태 구간(추격 끝 시각)
    chase_ends = []
    prev_state = None
    for m in monster:
        st = m.get("state")
        if prev_state == "Chase" and st != "Chase":
            chase_ends.append(m["t"])
        prev_state = st

    for who, ss in samples.items():
        if len(ss) < 20:
            continue
        players_total += 1
        duration = (ss[-1]["t"] - ss[0]["t"]) / 1000.0
        # 속도
        speeds = []
        for a, b in zip(ss, ss[1:]):
            dt = (b["t"] - a["t"]) / 1000.0
            if dt <= 0 or not a.get("alive", 1):
                speeds.append(None)
                continue
            d = dist2d((a["x"], a["z"]), (b["x"], b["z"])) / 100.0
            speeds.append(d / dt)
        moving = [v for v in speeds if v is not None and v > 0.5]
        if moving:
            run_fraction.append(sum(1 for v in moving if v > 4.2) / len(moving))
        near = []
        far = []
        talk = 0
        voice = 0
        light = 0
        alive_n = 0
        for s in ss:
            if not s.get("alive", 1):
                continue
            alive_n += 1
            talk += s.get("talk", 0)
            voice += 1 if s.get("voice", -100) > -45 else 0
            light += s.get("light", 0)
            m = monster_at(s["t"])
            if m is None or m.get("vent"):
                continue
            d = dist2d((s["x"], s["z"]), (m["x"], m["z"])) / 100.0
            (near if d <= 15 else far).append(s.get("crouch", 0))
        if near:
            crouch_near.append(sum(near) / len(near))
        if far:
            crouch_far.append(sum(far) / len(far))
        if alive_n:
            talk_fraction.append(talk / alive_n)
            voice_fraction.append(voice / alive_n)
            light_fraction.append(light / alive_n)

        # 추격 반응
        for e in events:
            if e.get("type") == "chase" and e.get("target") == who:
                t0 = e["t"]
                s0 = sample_at(who, t0)
                m0 = monster_at(t0)
                if s0 and m0:
                    chase_dist.append(dist2d((s0["x"], s0["z"]), (m0["x"], m0["z"])) / 100.0)
                window = [v for s, v in zip(ss[1:], speeds) if v is not None and t0 <= s["t"] <= t0 + 3000]
                if window:
                    chase_peak_speed.append(max(window))
                # 도망 지속: 속도 < 1 m/s가 2초 이상 이어지는 첫 시점
                still_since = None
                stop_t = None
                for s, v in zip(ss[1:], speeds):
                    if s["t"] < t0:
                        continue
                    if s["t"] > t0 + 30000:
                        break
                    if v is None:
                        break
                    if v < 1.0:
                        still_since = still_since or s["t"]
                        if s["t"] - still_since >= 2000:
                            stop_t = still_since
                            break
                    else:
                        still_since = None
                if stop_t is not None:
                    flee_seconds.append((stop_t - t0) / 1000.0)
                # 숨기
                booth_samples = [s for s in ss if t0 <= s["t"] <= t0 + 20000 and s.get("booth")]
                hide_after_chase.append(1 if booth_samples else 0)
                if booth_samples:
                    start = booth_samples[0]["t"]
                    end = start
                    for s in ss:
                        if s["t"] < start:
                            continue
                        if s.get("booth"):
                            end = s["t"]
                        else:
                            break
                    hide_seconds.append((end - start) / 1000.0)
        # 휴식: 추격 끝 → 다음 touch
        my_touches = sorted(t for m_id, d in first_touch.items() for w, t in d.items() if w == who)
        for ce in chase_ends:
            nxt = [t for t in my_touches if t > ce]
            if nxt:
                rest_seconds.append((nxt[0] - ce) / 1000.0)
        # 작업 시간·선택
        for m_id, d in first_touch.items():
            if who not in d:
                continue
            kind = placed.get(m_id, {}).get("kind", "?")
            if m_id in completed_at and who in mission_by.get(m_id, []):
                work_seconds[kind].append((completed_at[m_id] - d[who]) / 1000.0)
            # 선택: touch 10초 전 위치에서 가장 가까운 미완료 미션이었나
            s_prev = sample_at(who, d[who] - 10000)
            if s_prev and m_id in placed:
                pos = (s_prev["x"], s_prev["z"])
                open_missions = [p for p in placed.values() if completed_at.get(p["id"], 10**12) > d[who]]
                if len(open_missions) >= 2:
                    nearest = min(open_missions, key=lambda p: dist2d(pos, (p["x"], p["z"])))
                    nearest_rate.append(1 if nearest["id"] == m_id else 0)
                    my_floor = int(round(s_prev["y"] / 900.0))
                    same_floor_rate.append(1 if placed[m_id].get("floor") == my_floor else 0)
        # 배터리 교체·줍기·회복
        for a, b in zip(ss, ss[1:]):
            if b.get("bat", 0) < a.get("bat", 0) and b.get("charge", 0) > a.get("charge", 0):
                reload_charge.append(a.get("charge", 0))
        for item in ("Battery", "Recovery"):
            n = sum(1 for e in events if e.get("type") == "pickup" and e.get("who") == who and e.get("item") == item)
            if duration > 60:
                pickups_per10[item].append(n / duration * 600)
        last_hit = None
        for e in events:
            if e.get("type") == "hit" and e.get("target") == who:
                last_hit = e["t"]
            elif e.get("type") == "heal" and e.get("who") == who and last_hit is not None:
                heal_delay.append((e["t"] - last_hit) / 1000.0)
                last_hit = None
        calls = sum(1 for e in events if e.get("type") == "phone" and e.get("state") == "InCall")
        if head.get("players", 1) >= 2:
            calls_per_round.append(calls / head.get("players", 1))
        # 머무르기: 완료 → 5 m 이탈
        for m_id, t_done in completed_at.items():
            if who not in mission_by.get(m_id, []):
                continue
            s0 = sample_at(who, t_done)
            if not s0:
                continue
            for s in ss:
                if s["t"] <= t_done:
                    continue
                if dist2d((s["x"], s["z"]), (s0["x"], s0["z"])) / 100.0 > 5:
                    linger_seconds.append((s["t"] - t_done) / 1000.0)
                    break

    for e in events:
        if e.get("type") == "fail":
            fails[placed.get(e.get("mission"), {}).get("kind", "?")] += 1
    for m_id in completed_at:
        completes[placed.get(m_id, {}).get("kind", "?")] += 1

print(f"판 {rounds}개, 플레이어-판 {players_total}개 (버전 ≥ {'.'.join(map(str, MIN_VERSION))}, schema ≥ 3)\n")
print("| 항목 | 실제 플레이어 | 봇 설정 | 비고 |")
print("| --- | --- | --- | --- |")
print(f"| 이동 중 달리기 비율 | 중앙값 {fmt(med(run_fraction) and med(run_fraction)*100,'%',0)} (n={len(run_fraction)}) | 도망·급한 아이템 때만 달림 | 평소 이동도 달리는지 |")
print(f"| 웅크림 비율 (괴물 15 m 안 / 밖) | {fmt(mean(crouch_near) and mean(crouch_near)*100,'%',0)} / {fmt(mean(crouch_far) and mean(crouch_far)*100,'%',0)} | SneakDistance 안에서 웅크려 이동 | |")
print(f"| 추격 시작 때 괴물 거리 | 중앙값 {fmt(med(chase_dist),' m')} (n={len(chase_dist)}) | SightDistance 15 m, NearSense 6 m | |")
print(f"| 추격 뒤 3초 최고 속도 | 중앙값 {fmt(med(chase_peak_speed),' m/s')} | RunSpeed 5.5 | 5.5 근처면 바로 달림 |")
print(f"| 도망 지속(멈출 때까지) | 중앙값 {fmt(med(flee_seconds),'초')} (n={len(flee_seconds)}) | FleeSeconds 8 | |")
print(f"| 추격 뒤 20초 안 부스 숨기 | {fmt(mean(hide_after_chase) and mean(hide_after_chase)*100,'%',0)} (n={len(hide_after_chase)}) | 숨기 = 시야 밖 방에 정지 | 부스만 셈 |")
print(f"| 부스 숨은 시간 | 중앙값 {fmt(med(hide_seconds),'초')} (n={len(hide_seconds)}) | HideSeconds 10~30 | |")
print(f"| 추격 끝 → 다음 미션 만짐 | 중앙값 {fmt(med(rest_seconds),'초')} (n={len(rest_seconds)}) | RestSeconds 10~20 | |")
for kind in sorted(set(list(work_seconds) + list(completes))):
    ws = work_seconds.get(kind, [])
    bot = {"ValveMission": "4", "SecurityCodeMission": "4", "SwitchboardMission": "8", "GlassMazeMission": "15", "GeneratorMission": "부품당 1+시동 3", "RepairMission": "6(홀드)", "TelephoneBatteryMission": "-", "InfoExchangeMission": "읽기 3+통화 3"}.get(kind, "-")
    fr = fails.get(kind, 0)
    cp = completes.get(kind, 0)
    print(f"| {kind.replace('Mission','')} 첫 조작→완료 | 중앙값 {fmt(med(ws),'초')} (n={len(ws)}), 실패/완료 {fr}/{cp} | {bot}초, MistakeChance 0.2 | |")
print(f"| 가장 가까운 미완료 미션 선택 | {fmt(mean(nearest_rate) and mean(nearest_rate)*100,'%',0)} (n={len(nearest_rate)}) | MissionWeight 4 ÷ 거리 | 10초 전 위치 기준 |")
print(f"| 같은 층 미션 선택 | {fmt(mean(same_floor_rate) and mean(same_floor_rate)*100,'%',0)} | 층 보정 없음 | |")
print(f"| 배터리 교체 때 잔량 | 중앙값 {fmt(med(reload_charge),'%',0)} (n={len(reload_charge)}) | ReloadBelowCharge 20% | |")
for item in ("Battery", "Recovery"):
    print(f"| {item} 줍기 / 10분 | 평균 {fmt(mean(pickups_per10.get(item, [])),'개')} | BatteryWeight 1, 빈 칸 있을 때 | |")
print(f"| 피격 → 회복 캔 | 중앙값 {fmt(med(heal_delay),'초')} (n={len(heal_delay)}) | RecoverDelay 2~10 (도망 뒤) | |")
print(f"| 통화 성립 / 플레이어 (2인 이상 판) | 평균 {fmt(mean(calls_per_round),'회')} (판 n={len(calls_per_round)}) | PhoneWeight 2 | |")
print(f"| 완료 뒤 5 m 벗어나기 | 중앙값 {fmt(med(linger_seconds),'초')} (n={len(linger_seconds)}) | LingerSeconds 3~10 (미션 외) | |")
print(f"| 말하기 샘플 비율 (VAD / -45 dB 이상) | {fmt(mean(talk_fraction) and mean(talk_fraction)*100,'%',0)} / {fmt(mean(voice_fraction) and mean(voice_fraction)*100,'%',0)} | Talkativeness 성격 | 1인 판은 혼잣말 |")
print(f"| 손전등 켠 샘플 비율 | {fmt(mean(light_fraction) and mean(light_fraction)*100,'%',0)} | 손전등 성향 성격 | |")
