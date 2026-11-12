using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물이 이번 판에서 플레이어마다 직접 보고 겪은 것을 쌓는다(S15P31E107-576).
    // 괴물 행동을 바꾸지 않는다. 플레이어별 대응 행동과 학습 입력이 이 값을 읽는다.
    // 플레이어의 실제 위치를 몰래 쓰지 않는다. MonsterBrain이 본 순간과 겪은 사건만 넘긴다.
    public sealed class MonsterPlayerMemory
    {
        public enum Hideout
        {
            Cabinet,
            Barrel,
            Booth,
        }

        public enum Escape
        {
            // 쫓기 시작한 층과 다른 층에서 놓쳤다(계단으로 달아남).
            OtherFloor,

            // 놓친 곳 가까이에 다른 플레이어가 있었다.
            ToMate,
            SameFloor,
        }

        public sealed class Record
        {
            public int Chases;
            public int Hits;
            public int HidCabinet;
            public int HidBarrel;
            public int HidBooth;

            // 숨는 곳이 가까운 자리에서 놓친 뒤 수색이 끝날 때까지 못 찾은 횟수. 안 보이는 데서 숨는 사람의 근거다.
            public int VanishedNearHideout;
            public int EscapedOtherFloor;
            public int EscapedToMate;
            public int EscapedSameFloor;

            // 괴물 눈에 보인 시간과 그중 달리던 시간, 주변에 동료가 없던 시간(초).
            public float SeenSeconds;
            public float RunSeconds;
            public float AloneSeconds;

            internal Vector3 LastPosition;
            internal float LastSeenTime = float.NegativeInfinity;

            // 전화부스는 유리라 안이 보여 숨는 곳이 아니다. 들어간 횟수는 따로 남기되 숨기로 세지 않는다.
            public int Hides => HidCabinet + HidBarrel;
            public bool IsHider => Hides + VanishedNearHideout > 0;

            // 눈앞에서 가장 많이 쓴 숨는 곳. 본 적이 없으면 null이다.
            public Hideout? PreferredHideout
            {
                get
                {
                    if (Hides == 0)
                    {
                        return null;
                    }

                    return HidCabinet >= HidBarrel ? Hideout.Cabinet : Hideout.Barrel;
                }
            }
            public int Escapes => EscapedOtherFloor + EscapedToMate + EscapedSameFloor;
            public float RunRatio => SeenSeconds > 0f ? RunSeconds / SeenSeconds : 0f;
            public float AloneRatio => SeenSeconds > 0f ? AloneSeconds / SeenSeconds : 0f;
        }

        // 이보다 빠르면 달리는 것으로 본다. 플레이어 걷기와 달리기 속도 사이 값이다.
        private const float RunSpeed = 4f;

        // 이 거리 안에 다른 산 플레이어가 있으면 같이 다니는 것으로 본다.
        private const float MateDistance = 8f;

        // 보이는 것이 이보다 오래 끊겼다 이어지면 속도를 재지 않는다. 그 사이 이동은 본 것이 아니다.
        private const float SightGap = 0.5f;

        private readonly Dictionary<MonsterTarget, Record> _records =
            new Dictionary<MonsterTarget, Record>();

        // 처음 본 순서. 로그와 학습 입력이 같은 순서로 읽는다.
        private readonly List<MonsterTarget> _order = new List<MonsterTarget>();

        public IReadOnlyList<MonsterTarget> Known => _order;

        public Record Of(MonsterTarget target)
        {
            if (!_records.TryGetValue(target, out Record record))
            {
                record = new Record();
                _records[target] = record;
                _order.Add(target);
            }

            return record;
        }

        // 눈에 보이는 동안 매 프레임. 직전에 본 위치와의 차이로 속도를 잰다.
        public void Seen(MonsterTarget target)
        {
            Record record = Of(target);
            float elapsed = Time.time - record.LastSeenTime;
            if (elapsed > 0f && elapsed <= SightGap)
            {
                Vector3 moved = target.Position - record.LastPosition;
                moved.y = 0f;
                record.SeenSeconds += elapsed;
                if (moved.magnitude / elapsed >= RunSpeed)
                {
                    record.RunSeconds += elapsed;
                }

                if (!HasMateNear(target, target.Position))
                {
                    record.AloneSeconds += elapsed;
                }
            }

            record.LastPosition = target.Position;
            record.LastSeenTime = Time.time;
        }

        public void ChaseStarted(MonsterTarget target)
        {
            Of(target).Chases++;
        }

        public void Hit(MonsterTarget target)
        {
            Of(target).Hits++;
        }

        public void Hid(MonsterTarget target, Hideout hideout)
        {
            Record record = Of(target);
            switch (hideout)
            {
                case Hideout.Cabinet:
                    record.HidCabinet++;
                    break;
                case Hideout.Barrel:
                    record.HidBarrel++;
                    break;
                default:
                    record.HidBooth++;
                    break;
            }
        }

        public void Vanished(MonsterTarget target)
        {
            Of(target).VanishedNearHideout++;
        }

        // 쫓다 놓쳤을 때. 마지막으로 본 위치만으로 어떻게 달아났는지 가른다.
        public void Escaped(MonsterTarget target, Vector3 lastSeen, bool otherFloor)
        {
            Record record = Of(target);
            if (otherFloor)
            {
                record.EscapedOtherFloor++;
            }
            else if (HasMateNear(target, lastSeen))
            {
                record.EscapedToMate++;
            }
            else
            {
                record.EscapedSameFloor++;
            }
        }

        public string Summary()
        {
            var text = new StringBuilder();
            for (int i = 0; i < _order.Count; i++)
            {
                Record r = _records[_order[i]];
                if (i > 0)
                {
                    text.Append(" / ");
                }

                text.Append(
                    $"P{i + 1} 추격 {r.Chases}, 타격 {r.Hits}, "
                        + $"숨기 캐비닛 {r.HidCabinet}·드럼통 {r.HidBarrel}·부스 {r.HidBooth}·사라짐 {r.VanishedNearHideout}, "
                        + $"놓침 다른층 {r.EscapedOtherFloor}·동료쪽 {r.EscapedToMate}·같은층 {r.EscapedSameFloor}, "
                        + $"목격 {r.SeenSeconds:F0}초(달리기 {r.RunRatio * 100f:F0}%, 혼자 {r.AloneRatio * 100f:F0}%)"
                );
            }

            return text.ToString();
        }

        private static bool HasMateNear(MonsterTarget target, Vector3 position)
        {
            foreach (MonsterTarget other in MonsterTarget.Active)
            {
                if (
                    other != target
                    && other.IsAlive
                    && (other.Position - position).sqrMagnitude <= MateDistance * MateDistance
                )
                {
                    return true;
                }
            }

            return false;
        }
    }
}
