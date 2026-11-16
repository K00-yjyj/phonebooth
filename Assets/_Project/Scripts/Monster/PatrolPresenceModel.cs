using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 사람 판 로그로 학습한 "20초 뒤 이 순찰 지점 근처에 산 플레이어가 있을 확률"(S15P31E107-609).
    // docs/team/members/bongmin/notes/patrol_presence_train.py가 내보낸 JSON(작은 그래디언트 부스팅 트리)을 읽는다.
    // 입력 순서는 그 스크립트의 FEATURES와 같아야 한다.
    public sealed class PatrolPresenceModel
    {
        public enum Feature
        {
            FloorGap,
            HeardAge,
            VisitAge,
            MissionDistance,
            BoothDistance,
            Elapsed,
            Players,
            Stage,
            Floor,
        }

        [Serializable]
        private struct Node
        {
            // 잎이면 -1이고 Value가 그 트리의 기여값이다.
            public int Feature;
            public float Threshold;
            public int Left;
            public int Right;
            public float Value;
        }

        [Serializable]
        private sealed class Data
        {
            public string Source;
            public int Decisions;
            public string[] Features;
            public float Base;
            public float LearningRate;
            public int[] Roots;
            public Node[] Nodes;
        }

        private static readonly string[] _expectedFeatures =
        {
            "floor_gap",
            "heard_age",
            "visit_age",
            "mission_distance",
            "booth_distance",
            "elapsed",
            "players",
            "stage",
            "floor",
        };

        private static readonly Dictionary<TextAsset, PatrolPresenceModel> _cache =
            new Dictionary<TextAsset, PatrolPresenceModel>();

        private readonly Data _data;

        public static int FeatureCount => _expectedFeatures.Length;

        private PatrolPresenceModel(Data data)
        {
            _data = data;
        }

        // 같은 JSON은 한 번만 파싱한다. 형식이 맞지 않으면 null을 돌려주고 괴물은 기존 순찰 규칙을 쓴다.
        public static PatrolPresenceModel Load(TextAsset asset)
        {
            if (asset == null)
            {
                return null;
            }

            if (_cache.TryGetValue(asset, out PatrolPresenceModel cached))
            {
                return cached;
            }

            Data data = JsonUtility.FromJson<Data>(asset.text);
            PatrolPresenceModel model = IsValid(data, asset.name)
                ? new PatrolPresenceModel(data)
                : null;
            _cache[asset] = model;
            if (model != null)
            {
                Debug.Log(
                    $"[PatrolPresenceModel] {asset.name}: {data.Source} 자료로 만든 트리 {data.Roots.Length}개(노드 {data.Nodes.Length}개)를 읽었습니다."
                );
            }

            return model;
        }

        private static bool IsValid(Data data, string name)
        {
            if (
                data == null
                || data.Nodes == null
                || data.Roots == null
                || data.Roots.Length == 0
                || data.Features == null
                || data.Features.Length != _expectedFeatures.Length
            )
            {
                Debug.LogWarning(
                    $"[PatrolPresenceModel] {name}: 트리나 입력 목록이 없어 기존 순찰 규칙을 씁니다."
                );
                return false;
            }

            for (int i = 0; i < _expectedFeatures.Length; i++)
            {
                if (data.Features[i] != _expectedFeatures[i])
                {
                    Debug.LogWarning(
                        $"[PatrolPresenceModel] {name}: 입력 순서가 코드와 달라 기존 순찰 규칙을 씁니다."
                    );
                    return false;
                }
            }

            int count = data.Nodes.Length;
            foreach (int root in data.Roots)
            {
                if (root < 0 || root >= count)
                {
                    Debug.LogWarning(
                        $"[PatrolPresenceModel] {name}: 트리 시작 번호가 잘못됐습니다."
                    );
                    return false;
                }
            }

            foreach (Node node in data.Nodes)
            {
                if (
                    node.Feature >= 0
                    && (
                        node.Feature >= _expectedFeatures.Length
                        || node.Left < 0
                        || node.Left >= count
                        || node.Right < 0
                        || node.Right >= count
                    )
                )
                {
                    Debug.LogWarning($"[PatrolPresenceModel] {name}: 노드 번호가 잘못됐습니다.");
                    return false;
                }
            }

            return true;
        }

        // 트리마다 잎까지 내려가 기여값을 더한다. sklearn과 같게 "값 <= 문턱"이면 왼쪽이다.
        public float Probability(float[] features)
        {
            Node[] nodes = _data.Nodes;
            float sum = 0f;
            foreach (int root in _data.Roots)
            {
                Node node = nodes[root];
                while (node.Feature >= 0)
                {
                    node = nodes[features[node.Feature] <= node.Threshold ? node.Left : node.Right];
                }

                sum += node.Value;
            }

            return 1f / (1f + Mathf.Exp(-(_data.Base + _data.LearningRate * sum)));
        }
    }
}
