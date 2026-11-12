using FactoryEscape.Monster;
using FactoryEscape.Player;
using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 직접 플레이하는 컷. 컷이 켜지면 내 캐릭터를 시작 자리로 옮기고 몸을 보이게 해 컷 카메라가 3인칭으로 찍는다.
    // Record Take를 넣으면 이번 플레이를 그 테이크에 기록한다(팀원 역할). 기록할 때는 Record Start 자리에서 시작한다.
    // 기록은 Play를 끄거나 컷이 끝날 때 저장된다.
    public sealed class TrailerPlayer : MonoBehaviour
    {
        // 컷 카메라가 캐릭터를 바라보게 한다. 비우면 카메라 방향을 고정한다.
        [SerializeField]
        private CinemachineCamera _camera;

        [SerializeField]
        private Transform _start;

        [SerializeField]
        private TrailerGhostTake _recordTake;

        [SerializeField]
        private Transform _recordStart;

        // 진짜 괴물 AI가 돌아다니다 캐릭터를 잡으면 판이 끝나 촬영이 끊긴다. 직접 플레이하는 동안은 괴물을 치운다.
        [SerializeField]
        private bool _hideMonster = true;

        // 지금 기록 중인 테이크. 같은 테이크의 고스트는 기록하는 동안 숨는다.
        public static TrailerGhostTake Recording { get; private set; }

        private FirstPersonPlayerController _player;
        private Animator _animator;
        private AnimatorControllerParameter[] _parameters;
        private float _startedAt;

        private void OnEnable()
        {
            var network = NetworkManager.Singleton;
            var playerObject = network != null ? network.LocalClient?.PlayerObject : null;
            if (playerObject == null)
            {
                Debug.LogError("[Trailer] 내 플레이어를 찾지 못했습니다.");
                return;
            }

            _player = playerObject.GetComponent<FirstPersonPlayerController>();
            _animator = _player.GetComponentInChildren<Animator>();
            bool recording = _recordTake != null;
            MoveTo(recording && _recordStart != null ? _recordStart : _start);
            _player.SetCharacterVisible(true);
            if (_hideMonster)
            {
                foreach (var monster in FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None))
                {
                    monster.gameObject.SetActive(false);
                }
            }

            if (_camera != null)
            {
                _camera.LookAt = _player.transform;
            }

            if (recording)
            {
                BeginRecording();
            }
        }

        private void LateUpdate()
        {
            if (Recording != null && _player != null)
            {
                RecordFrame();
            }
        }

        private void OnDisable()
        {
            if (_player != null)
            {
                _player.SetCharacterVisible(false);
            }

            if (Recording == null)
            {
                return;
            }

            Debug.Log($"[Trailer] {Recording.name}에 {Recording.Duration:0.0}초를 기록했습니다.");
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(Recording);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(Recording);
#endif
            Recording = null;
        }

        private void MoveTo(Transform point)
        {
            if (point != null)
            {
                Place(point.position, point.eulerAngles.y);
            }
        }

        // 내 캐릭터를 옮긴다. 시작 자리가 판마다 다른 컷(TrailerMissionShot)이 쓴다.
        // 캐릭터 컨트롤러가 켜져 있으면 순간 이동을 되돌린다.
        public void Place(Vector3 position, float yaw)
        {
            if (_player == null)
            {
                return;
            }

            var body = _player.GetComponent<CharacterController>();
            body.enabled = false;
            _player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            body.enabled = true;
        }

        private void BeginRecording()
        {
            Recording = _recordTake;
            _recordTake.Frames.Clear();
            _recordTake.Values.Clear();
            _recordTake.Parameters.Clear();
            _parameters = System.Array.FindAll(
                _animator.parameters,
                parameter => parameter.type != AnimatorControllerParameterType.Trigger
            );
            foreach (var parameter in _parameters)
            {
                _recordTake.Parameters.Add(parameter.name);
            }

            _startedAt = Time.time;
        }

        private void RecordFrame()
        {
            var state = _animator.GetCurrentAnimatorStateInfo(0);
            Recording.Frames.Add(
                new TrailerGhostTake.Frame
                {
                    Time = Time.time - _startedAt,
                    Position = _player.transform.position,
                    Yaw = _player.transform.eulerAngles.y,
                    State = state.fullPathHash,
                    StateTime = state.normalizedTime,
                }
            );
            foreach (var parameter in _parameters)
            {
                switch (parameter.type)
                {
                    case AnimatorControllerParameterType.Float:
                        Recording.Values.Add(_animator.GetFloat(parameter.nameHash));
                        break;
                    case AnimatorControllerParameterType.Int:
                        Recording.Values.Add(_animator.GetInteger(parameter.nameHash));
                        break;
                    case AnimatorControllerParameterType.Bool:
                        Recording.Values.Add(_animator.GetBool(parameter.nameHash) ? 1f : 0f);
                        break;
                }
            }
        }
    }
}
