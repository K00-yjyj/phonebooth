using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Audio
{
    // 소리가 지나가는 길을 계산한다. 맵 생성기가 만든 방(상자)과 방 사이 통로(포털)를 그래프로 보고
    // 업계에서 쓰는 "방과 포털" 방식(Wwise Spatial Audio 등)처럼 두 가지 길 중 더 잘 들리는 쪽을 고른다.
    //   - 통로로 돌아가는 길: 걸어간 거리. 닫힌 문을 지날 때마다 ClosedDoorPenalty만큼 먼 것으로 치고 먹먹해진다.
    //   - 벽·바닥을 뚫는 직선: 수평 거리를 층마다 floorFactor, 같은 층 다른 방이면 WallFactor로 나눈다. 먹먹해진다.
    // 같은 맵을 모든 피어가 만들므로 각 피어가 같은 결과를 얻는다. 괴물 청각(서버)과 음성 재생(각 피어)이 같이 쓴다.
    public sealed class SoundRoomGraph : MonoBehaviour
    {
        // 닫힌 문 하나는 이만큼 더 먼 것으로 친다.
        public const float ClosedDoorPenalty = 10f;

        // 같은 층의 벽을 뚫을 때 들리는 거리 비율. 층간 감쇠와 같은 값으로 시작한다.
        public const float WallFactor = 0.35f;

        // 문을 찾을 때 허용하는 거리.
        private const float DoorSearchRadius = 1.5f;

        // 방 경계에 서 있을 때 어느 방인지 잃지 않도록 상자를 수평으로만 조금 키운다.
        // 위아래로 키우면 위층 바닥에 선 사람(발 위치 = 아래층 천장 높이)이 아래층 방에도 들어가 층간 감쇠가 사라진다.
        private const float RoomMargin = 0.3f;

        // 위치는 발바닥 기준이라 바닥 높이가 곧 아래층 상자의 윗면이다. 이만큼 올려서 서 있는 층의 방을 찾는다.
        // MonsterSettings.FloorOf의 층 판정과 같은 기준이다.
        private const float FootLift = 0.5f;

        private readonly List<Bounds> _rooms = new List<Bounds>();
        private readonly List<Portal> _portals = new List<Portal>();

        public static SoundRoomGraph Current { get; private set; }

        public struct SoundPath
        {
            // 들리는지 비교할 때 쓰는 거리. 반경 이하면 들린다.
            public float EffectiveDistance;

            // 닫힌 문이나 벽·바닥을 거쳐 먹먹하게 들리는지.
            public bool Muffled;

            // 소리가 들려오는 것처럼 보일 위치. 통로로 오면 듣는 사람 방의 통로 위치다.
            public Vector3 ApparentPosition;
        }

        private sealed class Portal
        {
            public Vector3 Position;
            public int RoomA;
            public int RoomB;
            public bool Closed;

            public bool Touches(int room)
            {
                return RoomA == room || RoomB == room;
            }
        }

        private void OnEnable()
        {
            Current = this;
        }

        private void OnDisable()
        {
            if (Current == this)
            {
                Current = null;
            }
        }

        // 맵 생성기가 방을 놓을 때 부른다. 반환값이 방 번호다.
        public int AddRoom(Bounds bounds)
        {
            bounds.Expand(new Vector3(RoomMargin * 2f, 0f, RoomMargin * 2f));
            _rooms.Add(bounds);
            return _rooms.Count - 1;
        }

        // 맵 생성기가 두 방이 이어진 문(통로)마다 한 번 부른다.
        public void AddPortal(Vector3 position, int roomA, int roomB)
        {
            _portals.Add(
                new Portal
                {
                    Position = position,
                    RoomA = roomA,
                    RoomB = roomB,
                }
            );
        }

        // 여닫는 문이 상태가 바뀔 때 모든 피어에서 부른다. 문 위치에서 가장 가까운 통로를 바꾼다.
        public void SetDoorClosed(Vector3 doorPosition, bool closed)
        {
            Portal nearest = null;
            float best = DoorSearchRadius * DoorSearchRadius;
            foreach (var portal in _portals)
            {
                float sqr = (portal.Position - doorPosition).sqrMagnitude;
                if (sqr <= best)
                {
                    best = sqr;
                    nearest = portal;
                }
            }

            if (nearest != null)
            {
                nearest.Closed = closed;
            }
        }

        // floorGap·floorFactor는 부르는 쪽의 층 계산(괴물·소음과 같은 기준)을 그대로 넘긴다.
        public SoundPath Trace(Vector3 source, Vector3 listener, int floorGap, float floorFactor)
        {
            var direct = Trace(source, listener, floorGap, floorFactor, out var route);
            return route.HasValue && route.Value.EffectiveDistance < direct.EffectiveDistance
                ? route.Value
                : direct;
        }

        // 벽·바닥을 뚫는 직선(같은 방이면 그냥 직선)을 돌려주고, 통로로 돌아가는 길이 있으면 route로 따로 준다.
        // 음성처럼 먹먹한 소리를 거리와 별도로 줄이는 쪽은 거리만으로 고르면 열린 문 길을 두고 벽 쪽을 고를 수 있어 둘 다 받는다.
        public SoundPath Trace(
            Vector3 source,
            Vector3 listener,
            int floorGap,
            float floorFactor,
            out SoundPath? route
        )
        {
            route = null;
            int sourceRoom = RoomAt(source);
            int listenerRoom = RoomAt(listener);
            var horizontal = new Vector2(listener.x - source.x, listener.z - source.z).magnitude;

            float throughFactor = Mathf.Pow(floorFactor, floorGap);
            bool sameRoom = sourceRoom >= 0 && sourceRoom == listenerRoom;
            if (!sameRoom && floorGap == 0 && sourceRoom >= 0 && listenerRoom >= 0)
            {
                throughFactor *= WallFactor;
            }

            var direct = new SoundPath
            {
                EffectiveDistance = horizontal / Mathf.Max(throughFactor, 0.0001f),
                Muffled = !sameRoom && (floorGap > 0 || sourceRoom >= 0 && listenerRoom >= 0),
                ApparentPosition = source,
            };
            if (sameRoom)
            {
                direct.EffectiveDistance = Vector3.Distance(source, listener);
                return direct;
            }

            if (sourceRoom < 0 || listenerRoom < 0)
            {
                return direct;
            }

            if (
                TryShortestPath(
                    source,
                    listener,
                    sourceRoom,
                    listenerRoom,
                    out var length,
                    out var closedDoors,
                    out var lastPortal
                )
            )
            {
                route = new SoundPath
                {
                    EffectiveDistance = length,
                    Muffled = closedDoors > 0,
                    ApparentPosition = lastPortal,
                };
            }

            return direct;
        }

        // 경계 여유 때문에 벽 근처에서는 이웃 방 상자에도 들어간다. 먼저 찾은 방을 쓰면 같은 방 두 사람이
        // 서로 다른 방(벽 너머)으로 잡혀 먹먹해지므로, 가장자리에서 가장 깊이 들어간 방을 고른다.
        private int RoomAt(Vector3 position)
        {
            position.y += FootLift;
            int best = -1;
            float bestDepth = float.MinValue;
            for (int i = 0; i < _rooms.Count; i++)
            {
                var room = _rooms[i];
                if (!room.Contains(position))
                {
                    continue;
                }

                float depth = Mathf.Min(
                    Mathf.Min(position.x - room.min.x, room.max.x - position.x),
                    Mathf.Min(position.z - room.min.z, room.max.z - position.z)
                );
                if (depth > bestDepth)
                {
                    bestDepth = depth;
                    best = i;
                }
            }

            return best;
        }

        // 통로를 노드로 본 다익스트라. 닫힌 문은 ClosedDoorPenalty만큼 더한다. 방·통로 수가 수십 개라 매번 계산해도 가볍다.
        private bool TryShortestPath(
            Vector3 source,
            Vector3 listener,
            int sourceRoom,
            int listenerRoom,
            out float length,
            out int closedDoors,
            out Vector3 lastPortal
        )
        {
            int count = _portals.Count;
            var cost = new float[count];
            var closedCount = new int[count];
            var done = new bool[count];
            for (int i = 0; i < count; i++)
            {
                cost[i] = float.MaxValue;
                if (_portals[i].Touches(sourceRoom))
                {
                    cost[i] = Vector3.Distance(source, _portals[i].Position) + Penalty(i);
                    closedCount[i] = _portals[i].Closed ? 1 : 0;
                }
            }

            length = float.MaxValue;
            closedDoors = 0;
            lastPortal = listener;
            while (true)
            {
                int current = -1;
                for (int i = 0; i < count; i++)
                {
                    if (
                        !done[i]
                        && cost[i] < float.MaxValue
                        && (current < 0 || cost[i] < cost[current])
                    )
                    {
                        current = i;
                    }
                }

                if (current < 0 || cost[current] >= length)
                {
                    break;
                }

                done[current] = true;
                var portal = _portals[current];
                if (portal.Touches(listenerRoom))
                {
                    float total = cost[current] + Vector3.Distance(portal.Position, listener);
                    if (total < length)
                    {
                        length = total;
                        closedDoors = closedCount[current];
                        lastPortal = portal.Position;
                    }
                }

                for (int next = 0; next < count; next++)
                {
                    if (done[next] || !SharesRoom(portal, _portals[next]))
                    {
                        continue;
                    }

                    float candidate =
                        cost[current]
                        + Vector3.Distance(portal.Position, _portals[next].Position)
                        + Penalty(next);
                    if (candidate < cost[next])
                    {
                        cost[next] = candidate;
                        closedCount[next] = closedCount[current] + (_portals[next].Closed ? 1 : 0);
                    }
                }
            }

            return length < float.MaxValue;
        }

        private float Penalty(int portal)
        {
            return _portals[portal].Closed ? ClosedDoorPenalty : 0f;
        }

        private static bool SharesRoom(Portal a, Portal b)
        {
            return a.Touches(b.RoomA) || a.Touches(b.RoomB);
        }
    }
}
