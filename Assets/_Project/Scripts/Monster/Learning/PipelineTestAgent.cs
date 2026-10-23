using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;

namespace FactoryEscape.Monster.Learning
{
    // ML-Agents 학습 파이프라인 검증용 에이전트. 바닥 위에서 목표 큐브까지 굴러가면 끝난다.
    // 괴물 AI와 무관하며 씬·빌드·서버 학습·.onnx 추론 흐름이 이어지는지만 확인한다.
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PipelineTestAgent : Agent
    {
        [SerializeField]
        private Transform _target;

        [SerializeField]
        private float _moveForce = 10f;

        // 바닥 중심에서 이 거리를 벗어나면 이탈로 본다. 기본 Plane(10 x 10)의 절반보다 조금 작게 둔다.
        [SerializeField]
        private float _arenaHalfSize = 4.5f;

        [SerializeField]
        private float _reachDistance = 1.2f;

        private Rigidbody _body;

        public override void Initialize()
        {
            _body = GetComponent<Rigidbody>();
        }

        public override void OnEpisodeBegin()
        {
            if (IsOutside(transform.localPosition))
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
                transform.localPosition = new Vector3(0f, 0.5f, 0f);
            }

            float range = _arenaHalfSize - 1f;
            _target.localPosition = new Vector3(
                Random.Range(-range, range),
                0.5f,
                Random.Range(-range, range)
            );
        }

        public override void CollectObservations(VectorSensor sensor)
        {
            // 목표 상대 위치 3, 자기 속도 3, 바닥 위 위치 2(이탈을 피하는 데 필요) = 8
            sensor.AddObservation(_target.localPosition - transform.localPosition);
            sensor.AddObservation(_body.linearVelocity);
            sensor.AddObservation(transform.localPosition.x / _arenaHalfSize);
            sensor.AddObservation(transform.localPosition.z / _arenaHalfSize);
        }

        public override void OnActionReceived(ActionBuffers actions)
        {
            Vector3 force = new Vector3(
                actions.ContinuousActions[0],
                0f,
                actions.ContinuousActions[1]
            );
            _body.AddForce(force * _moveForce);

            // 빨리 도착할수록 좋도록 매 스텝 조금씩 깎는다. MaxStep이 0이면 제한 없음.
            if (MaxStep > 0)
            {
                AddReward(-1f / MaxStep);
            }

            float distance = Vector3.Distance(transform.localPosition, _target.localPosition);
            if (distance < _reachDistance)
            {
                SetReward(1f);
                EndEpisode();
            }
            else if (IsOutside(transform.localPosition))
            {
                SetReward(-1f);
                EndEpisode();
            }
        }

        public override void Heuristic(in ActionBuffers actionsOut)
        {
            ActionSegment<float> continuous = actionsOut.ContinuousActions;
            continuous[0] = Input.GetAxis("Horizontal");
            continuous[1] = Input.GetAxis("Vertical");
        }

        private bool IsOutside(Vector3 position)
        {
            return position.y < 0f
                || Mathf.Abs(position.x) > _arenaHalfSize
                || Mathf.Abs(position.z) > _arenaHalfSize;
        }
    }
}
