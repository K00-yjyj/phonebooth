using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 기록한 테이크를 그대로 따라 하는 연출용 팀원. 컷이 켜지는 순간부터 같은 시간축으로 움직인다.
    // 겉모습은 내 플레이어 모델을 복사해 쓰므로 게임 캐릭터가 바뀌면 따라 바뀐다. 미션·문 같은 게임 요소는 건드리지 않는다.
    public sealed class TrailerGhost : MonoBehaviour
    {
        // 상태가 바뀔 때 섞는 시간. 게임 플레이어의 CrossFade와 같은 값이다.
        private const float StateBlendSeconds = 0.12f;

        [SerializeField]
        private TrailerGhostTake _take;

        private GameObject _visual;
        private Animator _animator;
        private int[] _parameterHashes;
        private AnimatorControllerParameterType[] _parameterTypes;
        private float _startedAt;
        private int _frame;
        private int _state;

        // 재생 중인 팀원 모습. 아직 만들지 않았으면 null이다.
        public Transform Visual => _visual != null ? _visual.transform : null;

        private void OnEnable()
        {
            _startedAt = Time.time;
            _frame = 0;
            _state = 0;
        }

        // 실행 중에 만든 테이크(예: TrailerMazeWalk)를 지금부터 처음부터 재생한다.
        public void Play(TrailerGhostTake take)
        {
            _take = take;
            _startedAt = Time.time;
            _frame = 0;
            _state = 0;
            if (_visual != null)
            {
                MapParameters();
            }
        }

        private void OnDisable()
        {
            if (_visual != null)
            {
                _visual.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            bool playable =
                _take != null && _take.Frames.Count > 0 && TrailerPlayer.Recording != _take;
            if (!playable || (_visual == null && !TryBuildVisual()))
            {
                if (_visual != null)
                {
                    _visual.SetActive(false);
                }

                return;
            }

            _visual.SetActive(true);
            var frames = _take.Frames;
            float time = Time.time - _startedAt;
            while (_frame < frames.Count - 1 && frames[_frame + 1].Time <= time)
            {
                _frame++;
            }

            var from = frames[_frame];
            var to = frames[Mathf.Min(_frame + 1, frames.Count - 1)];
            float blend =
                to.Time > from.Time
                    ? Mathf.Clamp01((time - from.Time) / (to.Time - from.Time))
                    : 0f;
            _visual.transform.SetPositionAndRotation(
                Vector3.Lerp(from.Position, to.Position, blend),
                Quaternion.Euler(0f, Mathf.LerpAngle(from.Yaw, to.Yaw, blend), 0f)
            );
            ApplyAnimation(from);
        }

        private void ApplyAnimation(TrailerGhostTake.Frame frame)
        {
            int stride = _parameterHashes.Length;
            int offset = _frame * stride;
            for (int i = 0; i < stride; i++)
            {
                float value = _take.Values[offset + i];
                switch (_parameterTypes[i])
                {
                    case AnimatorControllerParameterType.Float:
                        _animator.SetFloat(_parameterHashes[i], value);
                        break;
                    case AnimatorControllerParameterType.Int:
                        _animator.SetInteger(_parameterHashes[i], Mathf.RoundToInt(value));
                        break;
                    case AnimatorControllerParameterType.Bool:
                        _animator.SetBool(_parameterHashes[i], value > 0.5f);
                        break;
                }
            }

            // 게임 플레이어는 파라미터 외에 상태를 직접 바꾸기도 하므로 기록한 상태로 맞춘다.
            if (frame.State != _state)
            {
                _state = frame.State;
                _animator.CrossFade(_state, StateBlendSeconds, 0, frame.StateTime % 1f);
            }
        }

        // 내 플레이어가 스폰된 뒤에야 복사할 모델이 있다. 몸이 보이는 상태의 모델을 복사해 1인칭 전용 신발은 빠진다.
        private bool TryBuildVisual()
        {
            var network = NetworkManager.Singleton;
            var playerObject = network != null ? network.LocalClient?.PlayerObject : null;
            var source =
                playerObject != null ? playerObject.GetComponentInChildren<Animator>() : null;
            if (source == null)
            {
                return false;
            }

            // 내 캐릭터를 보여 주지 않는 컷(추격 등)에서는 몸이 1인칭용으로 숨어 있어 잠깐 보이게 하고 복사한다.
            // 내 캐릭터를 보여 주는 컷(TrailerPlayer)이 켜져 있지 않으면 다시 1인칭으로 숨긴다.
            var controller = playerObject.GetComponent<FirstPersonPlayerController>();
            controller.SetCharacterVisible(true);
            _visual = TrailerVisual.Copy(source.gameObject, transform, keepLights: false);
            if (FindAnyObjectByType<TrailerPlayer>() == null)
            {
                controller.SetCharacterVisible(false);
            }

            _animator = _visual.GetComponent<Animator>();
            MapParameters();
            return true;
        }

        private void MapParameters()
        {
            var parameters = _take.Parameters;
            _parameterHashes = new int[parameters.Count];
            _parameterTypes = new AnimatorControllerParameterType[parameters.Count];
            for (int i = 0; i < parameters.Count; i++)
            {
                _parameterHashes[i] = Animator.StringToHash(parameters[i]);
                _parameterTypes[i] = FindType(parameters[i]);
            }
        }

        private AnimatorControllerParameterType FindType(string parameterName)
        {
            foreach (var parameter in _animator.parameters)
            {
                if (parameter.name == parameterName)
                {
                    return parameter.type;
                }
            }

            // 없는 파라미터는 Trigger로 두어 적용하지 않는다.
            return AnimatorControllerParameterType.Trigger;
        }
    }
}
