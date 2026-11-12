using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster.Learning
{
    // 실제 판 로그로 학습한 "상황 → 다음 목적지" 결정트리(S15P31E107-511).
    // docs/team/members/bongmin/notes/bot_goal_train.py가 내보낸 JSON을 읽는다. 특징 순서와 라벨 순서는 그 스크립트와 같아야 한다.
    public sealed class PlayerBotGoalModel
    {
        public enum Label
        {
            Room,
            Item,
            Mission,
            Stay,
            Booth,
            Companion,
            Escape,
        }

        public enum Feature
        {
            MonsterDistance,
            MonsterSameFloor,
            ChasedNow,
            SinceChase,
            SinceSeen,
            Hits,
            Batteries,
            Charge,
            MissionsLeft,
            NearestMissionDistance,
            NearestMissionSameFloor,
            BoothDistance,
            MateDistance,
            ElapsedSeconds,
            Players,
        }

        [Serializable]
        public sealed class Movement
        {
            public int N;
            public float RunRatioMean;
            public float RunNeverShare;
            public float CrouchShare;
            public float MeanSpeed;
        }

        [Serializable]
        private sealed class MovementTable
        {
            public Movement Chased;
            public Movement Near;
            public Movement Far;
        }

        [Serializable]
        private sealed class Node
        {
            public int Feature;
            public float Threshold;
            public int Left;
            public int Right;
            public float[] Leaf;
        }

        [Serializable]
        private sealed class Data
        {
            public string Source;
            public int Segments;
            public string[] Features;
            public string[] Labels;
            public float Missing;
            public float NearDistance;
            public Node[] Nodes;
            public MovementTable Movement;
        }

        // 학습 스크립트의 FEATURES·LABELS와 같은 순서. 다르면 JSON을 거부한다.
        private static readonly string[] _expectedFeatures =
        {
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
        };

        private static readonly string[] _expectedLabels =
        {
            "room",
            "item",
            "mission",
            "stay",
            "booth",
            "companion",
            "escape",
        };

        private static readonly Dictionary<TextAsset, PlayerBotGoalModel> _cache =
            new Dictionary<TextAsset, PlayerBotGoalModel>();

        private readonly Data _data;
        private readonly float[] _probabilities = new float[_expectedLabels.Length];

        public static int FeatureCount => _expectedFeatures.Length;
        public static int LabelCount => _expectedLabels.Length;

        // 로그에 없던 값(괴물·미션·부스·동료 없음)에 넣는 거리. 학습 때와 같은 값이어야 트리가 같은 가지로 간다.
        public float Missing => _data.Missing;
        public float NearDistance => _data.NearDistance;
        public string Source => _data.Source;

        private PlayerBotGoalModel(Data data)
        {
            _data = data;
        }

        // 같은 JSON은 한 번만 파싱한다. 형식이 맞지 않으면 null을 돌려주고 봇은 규칙으로 돌아간다.
        public static PlayerBotGoalModel Load(TextAsset asset)
        {
            if (asset == null)
            {
                return null;
            }

            if (_cache.TryGetValue(asset, out PlayerBotGoalModel cached))
            {
                return cached;
            }

            Data data = JsonUtility.FromJson<Data>(asset.text);
            PlayerBotGoalModel model = IsValid(data, asset.name)
                ? new PlayerBotGoalModel(data)
                : null;
            _cache[asset] = model;
            // 실패 경고는 학습 빌드에서 꺼지므로, 읽혔다는 사실을 일반 로그로 남겨 서버 로그에서 확인한다.
            if (model != null)
            {
                Debug.Log(
                    $"[PlayerBotGoalModel] {asset.name}: 구간 {data.Segments}개로 만든 트리(노드 {data.Nodes.Length}개)를 읽었습니다."
                );
            }

            return model;
        }

        private static bool IsValid(Data data, string name)
        {
            if (
                data == null
                || data.Nodes == null
                || data.Nodes.Length == 0
                || data.Movement == null
                || data.Movement.Chased == null
                || data.Movement.Near == null
                || data.Movement.Far == null
            )
            {
                Debug.LogWarning(
                    $"[PlayerBotGoalModel] {name}: 노드나 이동 표가 없어 규칙 봇으로 돌아갑니다."
                );
                return false;
            }

            if (
                !SameSequence(data.Features, _expectedFeatures)
                || !SameSequence(data.Labels, _expectedLabels)
            )
            {
                Debug.LogWarning(
                    $"[PlayerBotGoalModel] {name}: 특징·라벨 순서가 코드와 달라 규칙 봇으로 돌아갑니다."
                );
                return false;
            }

            foreach (Node node in data.Nodes)
            {
                bool leaf = node.Feature < 0;
                if (leaf && (node.Leaf == null || node.Leaf.Length != _expectedLabels.Length))
                {
                    Debug.LogWarning(
                        $"[PlayerBotGoalModel] {name}: 잎 확률 수가 라벨 수와 다릅니다."
                    );
                    return false;
                }

                if (
                    !leaf
                    && (node.Feature >= _expectedFeatures.Length || node.Left < 0 || node.Right < 0)
                )
                {
                    Debug.LogWarning($"[PlayerBotGoalModel] {name}: 노드 인덱스가 잘못됐습니다.");
                    return false;
                }
            }

            return true;
        }

        private static bool SameSequence(string[] actual, string[] expected)
        {
            if (actual == null || actual.Length != expected.Length)
            {
                return false;
            }

            for (int i = 0; i < expected.Length; i++)
            {
                if (actual[i] != expected[i])
                {
                    return false;
                }
            }

            return true;
        }

        // 트리를 따라가 잎의 확률대로 목적지를 하나 뽑는다. sklearn과 같게 "값 <= 문턱"이면 왼쪽이다.
        public Label Sample(float[] features)
        {
            Node node = _data.Nodes[0];
            while (node.Feature >= 0)
            {
                int next = features[node.Feature] <= node.Threshold ? node.Left : node.Right;
                node = _data.Nodes[next];
            }

            float pick = UnityEngine.Random.value;
            for (int i = 0; i < node.Leaf.Length; i++)
            {
                pick -= node.Leaf[i];
                if (pick < 0f)
                {
                    return (Label)i;
                }
            }

            return Label.Room;
        }

        // 추격 중·괴물 15 m 안·그 밖의 실제 달리기·웅크림 비율.
        public Movement MovementFor(bool chased, float monsterDistance)
        {
            if (chased)
            {
                return _data.Movement.Chased;
            }

            return monsterDistance <= _data.NearDistance ? _data.Movement.Near : _data.Movement.Far;
        }
    }
}
