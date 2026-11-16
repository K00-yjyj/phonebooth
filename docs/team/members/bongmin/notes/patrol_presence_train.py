"""사람 판 로그로 "20초 뒤 이 순찰 지점 근처에 산 플레이어가 있을 확률"을 학습한다(S15P31E107-609).

실제 순찰 결정(`patrol`, mode rule)마다 그때 고를 수 있던 순찰 지점 전부를 한 줄씩 뽑는다.
입력은 괴물이 알 수 있는 것만 쓴다. 플레이어 위치는 정답(라벨)을 만들 때만 쓴다.
모델은 작은 그래디언트 부스팅(트리 60개, 깊이 3)이고 JSON으로 내보내 `PatrolPresenceModel`이 읽는다.
입력 이름·순서·계산식은 `PatrolPresenceTracker`와 같아야 한다.

사용: python -I patrol_presence_train.py <로그 폴더> <출력 폴더> [--min-version 1.0.9]
출력: patrol_presence.json(게임용), patrol_presence_options.csv, patrol_presence_report.md
"""
import bisect
import glob
import gzip
import json
import math
import os
import sys
from collections import Counter, defaultdict

import numpy as np
import pandas as pd
from sklearn.ensemble import GradientBoostingClassifier
from sklearn.metrics import roc_auc_score
from sklearn.model_selection import GroupKFold

# 아래 값은 PatrolPresenceTracker의 상수와 같아야 한다.
FLOOR_HEIGHT_CM = 900.0     # MonsterSettings._floorHeight
NEAR_CM = 1000.0            # 순찰 지점 근처로 치는 거리
FLOOR_PENALTY_CM = 3000.0   # 층이 다르면 거리에 더하는 값(층당)
HEARD_WINDOW_S = 120.0      # 이보다 오래된 소리는 못 들은 것으로 친다
NEVER_VISITED_EXTRA_S = 60.0
VISIT_CAP_S = 600.0
NO_FIXTURE_M = 99.99        # 남은 미션·부스가 없을 때 거리
LABEL_DELAY_MS = 20000      # 결정 뒤 이만큼 지난 때의 위치가 정답
POS_STALE_MS = 3000
# 전화 배터리 미션은 배치 뒤 자기 부스 위치로 옮겨 가서 로그의 placed 위치가 실제와 다르다. 미션 거리에서 뺀다(부스 거리에 잡힌다).
MOVING_MISSION = "TelephoneBatteryMission"

FEATURES = [
    "floor_gap",        # 괴물 층과 순찰 지점 층의 차이
    "heard_age",        # 이 지점에서 마지막으로 소리를 들은 뒤 지난 초(없으면 121)
    "visit_age",        # 괴물이 이 지점 10 m 안에 마지막으로 있던 뒤 지난 초
    "mission_distance", # 가장 가까운 남은 미션까지 m(층당 30 m 더함)
    "booth_distance",   # 가장 가까운 전화부스까지 m(층당 30 m 더함)
    "elapsed",          # 괴물 등장 뒤 지난 초
    "players",          # 판 시작 인원
    "stage",            # 단계(MissionDirector.Difficulty)
    "floor",            # 순찰 지점 층
]
TREES = 60
DEPTH = 3
LEARNING_RATE = 0.1
MIN_LEAF = 40


def version_tuple(v):
    parts = []
    for p in (v or "0").split("."):
        try:
            parts.append(int(p))
        except ValueError:
            parts.append(0)
    return tuple((parts + [0, 0, 0])[:3])


def floor_of(y):
    # MonsterSettings.FloorOf와 같은 식.
    return math.floor((y + 50.0) / FLOOR_HEIGHT_CM)


def near(p, w):
    return floor_of(p[1]) == floor_of(w[1]) and math.hypot(p[0] - w[0], p[2] - w[2]) <= NEAR_CM


def fixture_distance(fixtures, w):
    best = None
    for p in fixtures:
        d = math.hypot(p[0] - w[0], p[2] - w[2]) + abs(floor_of(p[1]) - floor_of(w[1])) * FLOOR_PENALTY_CM
        best = d if best is None else min(best, d)
    return NO_FIXTURE_M if best is None else min(best / 100.0, NO_FIXTURE_M)


def extract(root, min_version, modes=("rule",)):
    """modes: 채점할 순찰 방식. 학습은 규칙이 고른 결정만 쓴다(모델이 고른 결정으로 다시 배우면 자기 선택을 따라 배운다)."""
    rows = []
    decision = 0
    used = Counter()
    for match, path in enumerate(sorted(glob.glob(os.path.join(root, "**", "*.jsonl*"), recursive=True))):
        try:
            opener = gzip.open if path.endswith(".gz") else open
            with opener(path, "rt", encoding="utf-8") as fh:
                lines = [json.loads(l) for l in fh if l.strip()]
        except Exception:
            continue
        if not lines or lines[0].get("type") != "match" or version_tuple(lines[0].get("version")) < min_version:
            continue
        header = lines[0]
        used[header.get("version")] += 1
        events = sorted([e for e in lines[1:] if "t" in e], key=lambda e: e["t"])
        waypoints = {}
        players = defaultdict(list)
        monster = []
        for e in events:
            if e["type"] == "pos":
                if e["who"] == "m":
                    monster.append((e["t"], e["x"], e["y"], e["z"]))
                else:
                    players[e["who"]].append((e["t"], e["x"], e["y"], e["z"], e.get("alive", 1)))
            elif e["type"] == "waypoint":
                waypoints[e["id"]] = (e["x"], e["y"], e["z"])
        player_times = {k: [s[0] for s in v] for k, v in players.items()}
        monster_times = [s[0] for s in monster]
        track = np.array(monster, dtype=float) if monster else np.zeros((0, 4))
        track_floor = np.floor((track[:, 2] + 50.0) / FLOOR_HEIGHT_CM) if len(track) else np.zeros(0)

        def alive_at(t):
            out = []
            for who, samples in players.items():
                i = bisect.bisect_right(player_times[who], t) - 1
                if i >= 0 and t - samples[i][0] <= POS_STALE_MS and samples[i][4] == 1:
                    out.append(samples[i][1:4])
            return out

        booths = []
        missions = {}
        completed = set()
        heard = defaultdict(list)   # 순찰 지점 위치 -> 들은 시각
        for e in events:
            kind = e["type"]
            t = e["t"]
            if kind == "booth":
                booths.append((e["x"], e["y"], e["z"]))
            elif kind == "placed" and e.get("kind") != MOVING_MISSION:
                missions[e["id"]] = (e["x"], e["y"], e["z"])
            elif kind == "mission" and "mission" in e:
                completed.add(e["mission"])
            elif kind == "heard":
                heard[(e["x"], e["y"], e["z"])].append(t)
            elif kind == "patrol" and e.get("mode") in modes:
                options = [o for o in e.get("options", []) if o in waypoints]
                i = bisect.bisect_right(monster_times, t) - 1
                if len(options) < 2 or e.get("room") not in options or i < 0 or not alive_at(t):
                    continue
                later = alive_at(t + LABEL_DELAY_MS)
                monster_floor = floor_of(monster[i][2])
                past = track[: i + 1]
                past_floor = track_floor[: i + 1]
                left = [p for q, p in missions.items() if q not in completed]
                for o in options:
                    w = waypoints[o]
                    ages = [t - x for x in heard.get(w, ()) if t - x <= HEARD_WINDOW_S * 1000]
                    close = (np.hypot(past[:, 1] - w[0], past[:, 3] - w[2]) <= NEAR_CM) & (past_floor == floor_of(w[1]))
                    visit = (t - past[close][-1, 0]) / 1000.0 if close.any() else t / 1000.0 + NEVER_VISITED_EXTRA_S
                    rows.append({
                        "match": match, "decision": decision, "chosen": int(o == e["room"]),
                        "t": t, "x": w[0], "y": w[1], "z": w[2],
                        "hit": int(any(near(p, w) for p in later)),
                        "floor_gap": abs(monster_floor - floor_of(w[1])),
                        "heard_age": min(ages) / 1000.0 if ages else HEARD_WINDOW_S + 1,
                        "visit_age": min(visit, VISIT_CAP_S),
                        "mission_distance": fixture_distance(left, w),
                        "booth_distance": fixture_distance(booths, w),
                        "elapsed": t / 1000.0,
                        "players": header.get("players", 0),
                        "stage": header.get("difficulty", 0),
                        "floor": floor_of(w[1]),
                    })
                decision += 1
    return pd.DataFrame(rows), used


def new_model(seed=0):
    return GradientBoostingClassifier(
        n_estimators=TREES, max_depth=DEPTH, learning_rate=LEARNING_RATE,
        min_samples_leaf=MIN_LEAF, subsample=0.8, random_state=seed)


def export(model, x):
    """트리를 한 배열로 편다. 확률 = sigmoid(Base + LearningRate * 각 트리 잎 값의 합)."""
    nodes = []
    roots = []
    for stage in model.estimators_:
        tree = stage[0].tree_
        offset = len(nodes)
        roots.append(offset)
        for i in range(tree.node_count):
            leaf = tree.children_left[i] < 0
            nodes.append({
                "Feature": -1 if leaf else int(tree.feature[i]),
                "Threshold": 0.0 if leaf else float(tree.threshold[i]),
                "Left": -1 if leaf else offset + int(tree.children_left[i]),
                "Right": -1 if leaf else offset + int(tree.children_right[i]),
                "Value": float(tree.value[i][0][0]) if leaf else 0.0,
            })

    def leaf_sum(row):
        total = 0.0
        for root in roots:
            n = nodes[root]
            while n["Feature"] >= 0:
                n = nodes[n["Left"] if row[n["Feature"]] <= n["Threshold"] else n["Right"]]
            total += n["Value"]
        return total

    base = float(model.decision_function(x[:1])[0] - LEARNING_RATE * leaf_sum(x[0]))
    # 내보낸 트리가 sklearn과 같은 확률을 내는지 앞 500줄로 확인한다.
    ours = np.array([1 / (1 + math.exp(-(base + LEARNING_RATE * leaf_sum(r)))) for r in x[:500]])
    gap = float(np.abs(ours - model.predict_proba(x[:500])[:, 1]).max())
    return nodes, roots, base, gap


def main():
    root, out = sys.argv[1], sys.argv[2]
    min_version = (1, 0, 9)
    if "--min-version" in sys.argv:
        min_version = tuple(int(x) for x in sys.argv[sys.argv.index("--min-version") + 1].split("."))
    os.makedirs(out, exist_ok=True)
    df, used = extract(root, min_version)
    df.to_csv(os.path.join(out, "patrol_presence_options.csv"), index=False)
    x = df[FEATURES].values.astype(np.float32)
    y = df.hit.values
    by_decision = df.groupby("decision")

    # 판 단위로 나눠 평가한다(같은 판이 학습·평가 양쪽에 들어가면 점수가 부풀어 보인다).
    p = np.zeros(len(df))
    for train, test in GroupKFold(5).split(x, y, df.match.values):
        p[test] = new_model().fit(x[train], y[train]).predict_proba(x[test])[:, 1]
    df["p"] = p
    df["tie"] = np.random.default_rng(0).random(len(df))
    top = df.sort_values(["p", "tie"], ascending=[False, True]).groupby("decision").head(1)

    def weighted(power):
        w = df.p ** power
        return float(((w * df.hit).groupby(df.decision).sum() / w.groupby(df.decision).sum()).mean())

    def pct(v):
        return f"{v * 100:.1f}%"

    n = df.decision.nunique()
    top_hit = top.hit.mean()
    model = new_model().fit(x, y)
    nodes, roots, base, gap = export(model, x)
    source = f"{df.match.nunique()}판, 순찰 결정 {n}번, 버전 {min_version[0]}.{min_version[1]}.{min_version[2]} 이상"
    with open(os.path.join(out, "patrol_presence.json"), "w", encoding="utf-8") as fh:
        json.dump({
            "Source": source, "Decisions": n, "Features": FEATURES, "Base": base,
            "LearningRate": LEARNING_RATE, "Roots": roots, "Nodes": nodes,
        }, fh, ensure_ascii=False, separators=(",", ":"))

    order = np.argsort(-model.feature_importances_)
    lines = [
        "# 순찰 지점 플레이어 예측 모델 학습 결과",
        "",
        f"- 자료: {source}. 버전별 판 수 {dict(sorted(used.items()))}",
        f"- 후보 줄 {len(df)}개, 결정당 후보 평균 {len(df) / n:.1f}개, 정답 비율 {pct(y.mean())}",
        "- 정답: 결정 20초 뒤 그 순찰 지점 10 m 안(같은 층)에 산 플레이어가 있음",
        "",
        "## 적중률 (판 단위 5겹 분리)",
        "",
        "| 고르는 방법 | 적중 |",
        "| --- | --- |",
        f"| 후보 어딘가에 사람 있음(상한) | {pct(by_decision.hit.max().mean())} |",
        f"| 무작위 | {pct(by_decision.hit.mean().mean())} |",
        f"| 실제 게임 규칙이 고른 방 | {pct(df[df.chosen == 1].hit.mean())} |",
        f"| 모델 1등 방 | {pct(top_hit)} (±{math.sqrt(top_hit * (1 - top_hit) / n) * 100:.1f}) |",
        f"| 모델 확률 가중 무작위 | {pct(weighted(1))} |",
        f"| 모델 확률 제곱 가중 | {pct(weighted(2))} |",
        f"| 모델 확률 세제곱 가중 | {pct(weighted(3))} |",
        "",
        f"- AUC {roc_auc_score(y, p):.3f}",
        "",
        "## 인원별 (모델 1등 방)",
        "",
        "| 인원 | 결정 | 무작위 | 실제 규칙 | 모델 |",
        "| --- | --- | --- | --- | --- |",
    ]
    for count, sub in df.groupby("players"):
        lines.append(
            f"| {count} | {sub.decision.nunique()} | {pct(sub.groupby('decision').hit.mean().mean())} "
            f"| {pct(sub[sub.chosen == 1].hit.mean())} | {pct(top[top.players == count].hit.mean())} |")
    lines += [
        "",
        "## 모델",
        "",
        f"- 그래디언트 부스팅 트리 {TREES}개, 깊이 {DEPTH}, 노드 {len(nodes)}개",
        "- 입력 중요도: " + ", ".join(f"{FEATURES[i]} {model.feature_importances_[i]:.2f}" for i in order),
        f"- 내보낸 JSON과 sklearn 확률 차이 최대 {gap:.2e}",
        "",
    ]
    with open(os.path.join(out, "patrol_presence_report.md"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines))
    print("decisions", n, "rows", len(df), "nodes", len(nodes), "export gap", gap)


if __name__ == "__main__":
    main()
