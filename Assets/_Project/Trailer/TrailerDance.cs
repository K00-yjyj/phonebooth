using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 제자리에서 감정 표현(춤)을 하는 연출용 사람. 이 오브젝트 자리·방향에 서서 게임 감정 표현 동작을 반복한다.
    // 겉모습은 TrailerGhost처럼 내 플레이어 모델을 복사해 쓴다. 여러 명을 두면 같은 시간에 같이 춘다.
    [RequireComponent(typeof(TrailerGhost))]
    public sealed class TrailerDance : MonoBehaviour
    {
        // 게임 플레이어 Animator(NetworkPlayer.controller)의 감정 표현 레이어와 서 있기 상태(PlayerEmotes와 같다).
        private const string EmoteLayerName = "Emote";
        private static readonly int _idleState = Animator.StringToHash("Base Layer.Idle");

        // PlayerEmotes.Catalog의 State 이름: Wave, Point, Beckon, Cheer, Backflip, Capoeira, Spin, Dance, Shush.
        [SerializeField]
        private string _emote = "Dance";

        // 0~1. 같은 동작을 여러 명이 출 때 박자를 조금씩 엇갈리게 한다.
        [SerializeField, Range(0f, 1f)]
        private float _startOffset;

        private TrailerGhostTake _take;
        private Animator _animator;
        private int _layer = -1;
        private int _state;

        private void OnEnable()
        {
            _animator = null;
            _take = ScriptableObject.CreateInstance<TrailerGhostTake>();
            _take.name = "Dance";
            _take.Frames.Add(
                new TrailerGhostTake.Frame
                {
                    Position = transform.position,
                    Yaw = transform.eulerAngles.y,
                    State = _idleState,
                }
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

        // 모습은 TrailerGhost가 내 플레이어 스폰 뒤에 만들므로 생길 때까지 기다렸다가 춤을 건다.
        // 감정 표현 동작은 한 번 재생하고 끝나므로 끝나면 처음부터 다시 춘다.
        private void LateUpdate()
        {
            var visual = GetComponent<TrailerGhost>().Visual;
            if (visual == null)
            {
                return;
            }

            if (_animator == null)
            {
                _animator = visual.GetComponent<Animator>();
                _layer = _animator.GetLayerIndex(EmoteLayerName);
                _state = Animator.StringToHash(_emote);
                if (_layer < 0)
                {
                    Debug.LogWarning("[Trailer] 플레이어 Animator에 감정 표현 레이어가 없습니다.");
                    return;
                }

                _animator.SetLayerWeight(_layer, 1f);
                _animator.Play(_state, _layer, _startOffset);
                return;
            }

            if (_layer >= 0 && _animator.GetCurrentAnimatorStateInfo(_layer).normalizedTime >= 1f)
            {
                _animator.Play(_state, _layer, 0f);
            }
        }
    }
}
