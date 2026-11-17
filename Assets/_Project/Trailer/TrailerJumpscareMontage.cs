using System;
using FactoryEscape.Player;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 괴물별 게임 사망 점프스케어(DeathJumpscarePresenter)를 차례로 끊어 잇는다. 시각은 컷이 켜진 순간부터 잰 초다.
    // 각 장면은 덮치는 순간(프로필 PreRush + Rush)에서 Tail Seconds만큼 더 보여 주고 다음 괴물로 넘어가며, 마지막 장면만 끝까지 재생한다.
    // 매 장면 그 괴물을 카메라 정면 Distance 거리에 순간이동시켜 두고, 그 괴물이 죽인 것처럼 점프스케어를 시작한다.
    // 점프스케어는 시작하는 순간에만 괴물의 자리·자세를 읽으므로, 세워 둔 괴물은 같은 프레임에 지운다(화면에 그려지지 않음).
    // 시점·흔들림·줌·끌려가기는 게임 점프스케어 그대로 둔다. 괴물을 카메라 정면에 세워 장면마다 같은 시점에서 시작한다.
    public sealed class TrailerJumpscareMontage : MonoBehaviour
    {
        // 플레이어 눈높이(m). 바닥을 못 찾을 때 카메라에서 이만큼 내린다.
        private const float EyeHeight = 1.55f;

        [Serializable]
        private struct Clip
        {
            public MonsterJumpscareProfile Profile;

            // 이 괴물의 게임 프리팹(Monster.prefab, Variants/Monster_*.prefab).
            public GameObject Monster;

            [Min(0f)]
            public float TailSeconds;
        }

        [SerializeField]
        private Camera _camera;

        [SerializeField, Min(0f)]
        private float _startAt;

        // 점프스케어 시작 때 괴물이 서 있는 카메라와의 수평 거리(m).
        [SerializeField, Min(0.3f)]
        private float _distance = 1.6f;

        [SerializeField]
        private Clip[] _clips = Array.Empty<Clip>();

        private float _enabledAt;
        private int _index;
        private float _clipEnd;
        private DeathJumpscarePresenter _presenter;

        private void OnEnable()
        {
            _enabledAt = Time.time;
            _index = -1;
        }

        private void Update()
        {
            bool started = Time.time - _enabledAt >= _startAt;
            bool clipRunning = _index >= 0 && Time.time < _clipEnd;
            bool lastClip = _index == _clips.Length - 1;
            if (!started || clipRunning || lastClip)
            {
                return;
            }

            // 지우고 바로 다음 장면을 만든다. 새 장면은 만드는 프레임부터 그려 사이에 빈 화면이 끼지 않는다.
            StopClip();
            _index++;
            var clip = _clips[_index];
            var view = _camera.transform;
            var killer = PlaceKiller(clip.Monster, view);
            _presenter = DeathJumpscarePresenter.Play(
                clip.Profile,
                _camera,
                view.position,
                view.rotation,
                killer.transform
            );
            Destroy(killer);
            _clipEnd =
                Time.time
                + clip.Profile.PreRushSeconds
                + clip.Profile.RushSeconds
                + clip.TailSeconds;
        }

        // 카메라 정면 바닥에 카메라를 보고 서 있는 괴물 모습. 실제 괴물처럼 Locomotion 첫 자세를 잡아 둔다.
        private GameObject PlaceKiller(GameObject monster, Transform view)
        {
            var forward = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            // 컷마다 층이 달라 카메라 아래 바닥에 세운다. 바닥을 못 찾으면 눈높이만큼 내린다.
            var spot = view.position + forward * _distance;
            spot.y = Physics.Raycast(
                spot,
                Vector3.down,
                out var floor,
                EyeHeight * 2f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            )
                ? floor.point.y
                : view.position.y - EyeHeight;
            // 괴물 전용 사망 연출(BigEyes 삼키기 등, IJumpscareShot)은 죽인 괴물에 붙어 있어 점프스케어가 같이 복사해 쓴다.
            // 지우면 일반 덮치기로 나오므로 남기고, 게임 괴물처럼 켜 둔다.
            var killer = TrailerVisual.Copy(
                monster,
                transform,
                keepLights: false,
                typeof(IJumpscareShot)
            );
            foreach (var part in killer.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (part is IJumpscareShot)
                {
                    part.enabled = true;
                }
            }

            killer.transform.SetPositionAndRotation(
                spot,
                Quaternion.LookRotation(-forward, Vector3.up)
            );
            var animator = killer.GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            // 방금 만든 모습은 아직 화면에 그려진 적이 없어, 기본 컬링(CullUpdateTransforms)이면 Update해도 뼈가 T자 자세로 남는다.
            // 점프스케어는 이 자세에서 시작해 섞으므로, 그대로 두면 장면 첫 프레임에 T자 자세가 번쩍 보인다.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Update(0f);
            return killer;
        }

        private void OnDisable()
        {
            StopClip();
        }

        private void StopClip()
        {
            if (_presenter != null)
            {
                Destroy(_presenter.gameObject);
            }

            _presenter = null;
        }
    }
}
