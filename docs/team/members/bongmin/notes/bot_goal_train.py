"""bot_segments.py가 만든 구간 표로 "상황 → 목적지" 분류기를 학습하고 사람 분포 재현을 본다.

사용: python -I bot_goal_train.py segments.csv [출력 폴더]
출력: goal_tree.json(봇이 읽는 결정트리), goal_train_report.md(지표·분포 비교)
"""
import csv
import json
import os
import statistics
import sys
from collections import Counter, defaultdict

import numpy as np
from sklearn.ensemble import HistGradientBoostingClassifier
from sklearn.metrics import accuracy_score, log_loss
from sklearn.tree import DecisionTreeClassifier

SRC = sys.argv[1]
OUT_DIR = sys.argv[2] if len(sys.argv) > 2 else os.path.dirname(os.path.abspath(SRC))
EVAL_ROUNDS = 13          # 판 단위로 떼어 두는 평가 판 수
TREE_DEPTH = 5
MIN_LEAF = 25             # 잎 하나에 최소 구간 수. 작으면 드문 상황을 외운다.
MISSING = 999.0           # 괴물·미션·부스·동료가 없을 때 거리 대신 넣는 값
PRIOR_BLEND = 0.15        # 잎 확률에 전체 분포를 이만큼 섞는다. 0%짜리 선택을 없애고 드문 잎의 과신을 줄인다.

# 봇이 매 결정마다 만들 수 있는 값만 특징으로 쓴다(순서가 goal_tree.json의 feature 인덱스).
FEATURES = [
    "mon_dist",
    "mon_same_floor",
    "chased_now",
    "since_chase",
    "since_seen",
    "hits",
    "bat",
    "charge",
    "missions_left",
    "nearest_mission_d",
    "nearest_mission_same_floor",
    "booth_d",
    "mate_d",
    "elapsed_s",
    "players",
]
# killed는 선택이 아니라 결과라 뺀다. 나머지 7종이 봇의 목표다.
LABELS = ["room", "item", "mission", "stay", "booth", "companion", "escape"]


def num(v, default=MISSING):
    if v in ("", "None"):
        return default
    if v == "True":
        return 1.0
    if v == "False":
        return 0.0
    return float(v)


rows = list(csv.DictReader(open(SRC, encoding="utf-8")))
rows = [r for r in rows if r["label"] in LABELS]
for r in rows:
    r["elapsed_s"] = str(float(r["t0"]) / 1000.0)
    r["since_chase"] = r["since_chase"] if r["since_chase"] not in ("", "None") else "9999"
    r["since_seen"] = r["since_seen"] if r["since_seen"] not in ("", "None") else "9999"

files = sorted({r["file"] for r in rows})
rng = np.random.default_rng(7)
eval_files = set(rng.choice(files, size=min(EVAL_ROUNDS, len(files) // 4), replace=False))
train = [r for r in rows if r["file"] not in eval_files]
test = [r for r in rows if r["file"] in eval_files]


def xy(rs):
    X = np.array([[num(r[f]) for f in FEATURES] for r in rs], dtype=np.float32)
    y = np.array([LABELS.index(r["label"]) for r in rs])
    return X, y


Xtr, ytr = xy(train)
Xte, yte = xy(test)

tree = DecisionTreeClassifier(max_depth=TREE_DEPTH, min_samples_leaf=MIN_LEAF, random_state=0).fit(Xtr, ytr)
boost = HistGradientBoostingClassifier(max_depth=4, max_iter=120, learning_rate=0.05, random_state=0).fit(Xtr, ytr)

# 기준선: 상황을 안 보고 학습 분포대로만 뽑기
prior = np.bincount(ytr, minlength=len(LABELS)) / len(ytr)
prior_proba = np.tile(prior, (len(yte), 1))


def smooth(proba):
    return (1 - PRIOR_BLEND) * proba + PRIOR_BLEND * prior

report = []
P = report.append
P(f"# 목적지 분류기 학습 결과\n")
P(f"구간 {len(rows)}개(killed 제외), 학습 {len(train)}개 / 평가 {len(test)}개(판 {len(eval_files)}개 분리).\n")
P("| 모델 | 정확도 | log-loss |")
P("| --- | --- | --- |")
for name, proba in (
    ("분포만(기준선)", prior_proba),
    (f"결정트리(깊이 {TREE_DEPTH}, 잎 ≥{MIN_LEAF}, 분포 {PRIOR_BLEND:.0%} 섞음)", smooth(tree.predict_proba(Xte))),
    ("그래디언트 부스팅", boost.predict_proba(Xte)),
):
    P(f"| {name} | {100 * accuracy_score(yte, proba.argmax(1)):.0f}% | {log_loss(yte, proba, labels=list(range(len(LABELS)))):.3f} |")


def dist_table(title, mask):
    """평가 판의 상황별로 사람 실제 분포와 모델이 뽑은 분포를 나란히."""
    idx = np.where(mask)[0]
    if len(idx) < 15:
        return
    human = np.bincount(yte[idx], minlength=len(LABELS)) / len(idx)
    t = smooth(tree.predict_proba(Xte[idx])).mean(0)
    b = boost.predict_proba(Xte[idx]).mean(0)
    P(f"\n### {title} (n={len(idx)})\n")
    P("| 목적지 | 사람 | 트리 | 부스팅 |")
    P("| --- | --- | --- | --- |")
    for i, lab in enumerate(LABELS):
        P(f"| {lab} | {100 * human[i]:.0f}% | {100 * t[i]:.0f}% | {100 * b[i]:.0f}% |")


P("\n## 상황별 분포 재현(평가 판)\n")
P("모델 열은 그 상황들에서 모델이 내는 확률의 평균이다. 봇은 이 확률대로 뽑는다.")
f = {name: i for i, name in enumerate(FEATURES)}
dist_table("전체", np.ones(len(yte), bool))
dist_table("추격 중", Xte[:, f["chased_now"]] == 1)
dist_table("평상시, 괴물 15 m 안", (Xte[:, f["chased_now"]] == 0) & (Xte[:, f["mon_dist"]] <= 15))
dist_table("평상시, 괴물 15 m 밖", (Xte[:, f["chased_now"]] == 0) & (Xte[:, f["mon_dist"]] > 15) & (Xte[:, f["mon_dist"]] < MISSING))
dist_table("피격 1회 이상", Xte[:, f["hits"]] >= 1)
dist_table("남은 미션 0", Xte[:, f["missions_left"]] == 0)
dist_table("남은 미션 1~2", (Xte[:, f["missions_left"]] >= 1) & (Xte[:, f["missions_left"]] <= 2))

# 특징 중요도(트리)
P("\n## 결정트리가 많이 본 특징\n")
for i in np.argsort(tree.feature_importances_)[::-1][:8]:
    if tree.feature_importances_[i] > 0:
        P(f"- {FEATURES[i]}: {100 * tree.feature_importances_[i]:.0f}%")

# 이동 방식 표: 목적지·추격 여부·괴물 거리별 달리기·웅크림 비율(봇이 구간마다 뽑는다)
P("\n## 이동 방식(전체 구간)\n")
P("| 상황 | n | 달리기 비율 평균 | 달리기 0인 비율 | 웅크림 쓴 비율 | 평균 속도 |")
P("| --- | --- | --- | --- | --- | --- |")
move = {}
def bucket(r):
    if r["chased_now"] == "1":
        return "chased"
    d = num(r["mon_dist"])
    return "near" if d <= 15 else "far"
groups = defaultdict(list)
for r in rows:
    groups[bucket(r)].append(r)
for key in ("chased", "near", "far"):
    rs = groups[key]
    run = [float(r["run_ratio"]) for r in rs]
    cr = [float(r["crouch_ratio"]) for r in rs]
    sp = [float(r["mean_speed"]) for r in rs]
    move[key] = {
        "n": len(rs),
        "runRatioMean": round(statistics.mean(run), 3),
        "runNeverShare": round(sum(1 for x in run if x == 0) / len(rs), 3),
        "crouchShare": round(sum(1 for x in cr if x > 0) / len(rs), 3),
        "meanSpeed": round(statistics.mean(sp), 2),
    }
    m = move[key]
    P(f"| {key} | {m['n']} | {100 * m['runRatioMean']:.0f}% | {100 * m['runNeverShare']:.0f}% | {100 * m['crouchShare']:.0f}% | {m['meanSpeed']:.2f} m/s |")

# 봇이 읽을 트리 내보내기: 전체 자료로 다시 학습한 트리
X_all, y_all = xy(rows)
tree_all = DecisionTreeClassifier(max_depth=TREE_DEPTH, min_samples_leaf=MIN_LEAF, random_state=0).fit(X_all, y_all)
prior_all = np.bincount(y_all, minlength=len(LABELS)) / len(y_all)
t_ = tree_all.tree_
nodes = []
for i in range(t_.node_count):
    # Unity JsonUtility가 읽으므로 모든 노드에 같은 키를 쓴다(잎은 Feature -1).
    if t_.children_left[i] == -1:
        counts = t_.value[i][0]
        probs = (1 - PRIOR_BLEND) * counts / counts.sum() + PRIOR_BLEND * prior_all
        nodes.append({"Feature": -1, "Threshold": 0.0, "Left": -1, "Right": -1, "Leaf": [round(float(p), 4) for p in probs]})
    else:
        nodes.append(
            {
                "Feature": int(t_.feature[i]),
                "Threshold": round(float(t_.threshold[i]), 3),
                "Left": int(t_.children_left[i]),
                "Right": int(t_.children_right[i]),
                "Leaf": [],
            }
        )


def pascal(m):
    return {"N": m["n"], "RunRatioMean": m["runRatioMean"], "RunNeverShare": m["runNeverShare"], "CrouchShare": m["crouchShare"], "MeanSpeed": m["meanSpeed"]}


model = {
    "Source": os.path.basename(SRC),
    "Segments": len(rows),
    "Features": FEATURES,
    "Labels": LABELS,
    "Missing": MISSING,
    "NearDistance": 15.0,
    "Nodes": nodes,
    "Movement": {"Chased": pascal(move["chased"]), "Near": pascal(move["near"]), "Far": pascal(move["far"])},
}
os.makedirs(OUT_DIR, exist_ok=True)
with open(os.path.join(OUT_DIR, "goal_tree.json"), "w", encoding="utf-8") as fh:
    json.dump(model, fh, ensure_ascii=False, indent=1)
with open(os.path.join(OUT_DIR, "goal_train_report.md"), "w", encoding="utf-8") as fh:
    fh.write("\n".join(report) + "\n")
print("\n".join(report))
print(f"\n트리 노드 {len(nodes)}개 → {os.path.join(OUT_DIR, 'goal_tree.json')}")
