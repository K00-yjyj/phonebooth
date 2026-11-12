using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 정한 지점들을 차례로 지나며 질주하는 연출용 사람(추격 컷의 도망치는 사람).
    // 컷이 켜질 때 지점 위치로 질주 테이크를 만들어 같은 오브젝트의 TrailerGhost로 재생한다.
    // 지점은 Scene 뷰에서 옮겨 동선을 바꾼다.
    [RequireComponent(typeof(TrailerGhost))]
    public sealed class TrailerRun : MonoBehaviour
    {
        // 게임 플레이어 Animator(NetworkPlayer.controller)의 질주 상태와 파라미터. 컨트롤러가 바뀌면 함께 바꾼다.
        private static readonly string[] _parameters =
        {
            "IsMoving",
            "IsSprinting",
            "IsCrouching",
            "MoveX",
            "MoveY",
        };
        private static readonly float[] _sprinting = { 1f, 1f, 0f, 0f, 1f };
        private static readonly int _runState = Animator.StringToHash("Base Layer.Run");

        [SerializeField]
        private Transform[] _path;

        // 게임 질주 속도(FirstPersonPlayerController 5m/s)와 같게 둔다.
        [SerializeField, Min(0.1f)]
        private float _speed = 5f;

        [SerializeField, Min(1f)]
        private float _turnDegreesPerSecond = 540f;

        private TrailerGhostTake _take;

        private void OnEnable()
        {
            if (_path == null || _path.Length < 2)
            {
                Debug.LogWarning("[Trailer] 질주 지점이 2개 이상 있어야 합니다.");
                return;
            }

            var corners = new Vector3[_path.Length];
            for (int i = 0; i < _path.Length; i++)
            {
                corners[i] = _path[i].position;
            }

            _take = TrailerGhostTake.FromPath(
                "Run",
                corners,
                _speed,
                _turnDegreesPerSecond,
                _runState,
                _parameters,
                _sprinting
            );
            GetComponent<TrailerGhost>().Play(_take);
        }

        private void OnDisable()
        {
            if (_take != null)
            {
                Destroy(_take);
                _take = null;
            }
        }
    }
}
