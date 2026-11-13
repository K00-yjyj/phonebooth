using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 직접 플레이한 움직임 한 번(테이크). TrailerPlayer가 기록하고 TrailerGhost가 그대로 따라 한다.
    // 팀원 역할을 한 명씩 찍어 쌓으면 혼자서도 여러 명이 움직이는 장면을 만들 수 있다.
    [CreateAssetMenu(menuName = "Factory Escape/Trailer Ghost Take")]
    public sealed class TrailerGhostTake : ScriptableObject
    {
        [Serializable]
        public struct Frame
        {
            public float Time;
            public Vector3 Position;
            public float Yaw;
            public int State;
            public float StateTime;
        }

        // 플레이어 Animator 파라미터 이름. 프레임마다 같은 순서로 값을 저장한다(bool은 0/1).
        [SerializeField]
        private List<string> _parameters = new List<string>();

        [SerializeField]
        private List<Frame> _frames = new List<Frame>();

        [SerializeField]
        private List<float> _values = new List<float>();

        public List<string> Parameters => _parameters;
        public List<Frame> Frames => _frames;
        public List<float> Values => _values;

        public float Duration => Frames.Count > 0 ? Frames[Frames.Count - 1].Time : 0f;

        private const float SampleSeconds = 1f / 30f;

        // 꺾는 곳 이만큼 앞에서부터 다음 방향으로 돈다.
        private const float TurnLeadMeters = 0.5f;

        // 꺾는 점들을 같은 속도로 이어 가는 테이크를 실행 중에 만든다(TrailerMazeWalk·TrailerRun).
        // 칸마다 멈추지 않고 꺾는 곳에서만 부드럽게 방향을 튼다. 애니메이션 상태와 파라미터 값은 내내 같다.
        public static TrailerGhostTake FromPath(
            string takeName,
            IReadOnlyList<Vector3> corners,
            float speed,
            float turnDegreesPerSecond,
            int state,
            IReadOnlyList<string> parameters,
            IReadOnlyList<float> values
        )
        {
            var take = CreateInstance<TrailerGhostTake>();
            take.name = takeName;
            take.Parameters.AddRange(parameters);
            var position = corners[0];
            float yaw = YawOf(corners[1] - corners[0]);
            float time = 0f;
            int target = 1;
            while (target < corners.Count)
            {
                var toTarget = corners[target] - position;
                toTarget.y = 0f;
                float distance = toTarget.magnitude;
                float aim = YawOf(toTarget);
                if (distance < TurnLeadMeters && target < corners.Count - 1)
                {
                    aim = YawOf(corners[target + 1] - corners[target]);
                }

                yaw = Mathf.MoveTowardsAngle(yaw, aim, turnDegreesPerSecond * SampleSeconds);
                take.Frames.Add(
                    new Frame
                    {
                        Time = time,
                        Position = position,
                        Yaw = yaw,
                        State = state,
                    }
                );
                take.Values.AddRange(values);

                float step = speed * SampleSeconds;
                if (step >= distance)
                {
                    position = corners[target];
                    target++;
                }
                else
                {
                    position += toTarget / distance * step;
                }

                time += SampleSeconds;
            }

            return take;
        }

        private static float YawOf(Vector3 direction)
        {
            return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }
    }
}
