using System;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 라운드마다 등장할 괴물 종류와 비율. MonsterSpawner가 서버에서 라운드 시작 때 한 번 고른다.
    // 클라이언트는 서버가 스폰한 프리팹을 그대로 받으므로 모든 피어가 같은 괴물을 본다.
    // 첫 라운드와 그 뒤 라운드의 비율을 따로 두고, 합이 100이 아니어도 비율로 나눈다.
    [CreateAssetMenu(fileName = "MonsterRoster", menuName = "Factory Escape/Monster Roster")]
    public sealed class MonsterRoster : ScriptableObject
    {
        // Resources에서 찾는 이름. 스포너가 씬 설정 없이 읽는다.
        public const string ResourcePath = "MonsterRoster";

        [Serializable]
        public struct Entry
        {
            public NetworkObject Prefab;

            [Min(0f)]
            public float FirstRoundWeight;

            [Min(0f)]
            public float LaterRoundWeight;
        }

        [SerializeField]
        private Entry[] _entries = Array.Empty<Entry>();

        public int Count => _entries.Length;

        public static MonsterRoster Load()
        {
            return Resources.Load<MonsterRoster>(ResourcePath);
        }

        public Entry this[int index] => _entries[index];

        // completedRounds는 이미 끝낸 라운드 수(0이면 1라운드), roll은 0 이상 1 미만의 난수다.
        // 같은 입력이면 늘 같은 결과라 고정 시드 검증에 쓴다. 고를 수 있는 괴물이 없으면 -1이다.
        public int PickIndex(int completedRounds, double roll)
        {
            float total = 0f;
            foreach (var entry in _entries)
            {
                total += Weight(entry, completedRounds);
            }

            if (total <= 0f)
            {
                return -1;
            }

            double pick = roll * total;
            int last = -1;
            for (int i = 0; i < _entries.Length; i++)
            {
                float weight = Weight(_entries[i], completedRounds);
                if (weight <= 0f)
                {
                    continue;
                }

                last = i;
                pick -= weight;
                if (pick < 0d)
                {
                    return i;
                }
            }

            return last;
        }

        // 그 라운드에서 이 괴물이 나올 확률(0~1).
        public float Chance(int index, int completedRounds)
        {
            float total = 0f;
            foreach (var entry in _entries)
            {
                total += Weight(entry, completedRounds);
            }

            return total > 0f ? Weight(_entries[index], completedRounds) / total : 0f;
        }

        private static float Weight(Entry entry, int completedRounds)
        {
            if (entry.Prefab == null)
            {
                return 0f;
            }

            return completedRounds <= 0 ? entry.FirstRoundWeight : entry.LaterRoundWeight;
        }
    }
}
