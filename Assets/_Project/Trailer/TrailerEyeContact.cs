using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // BigEyes 능력 컷용. TrailerMonster와 같은 오브젝트에 붙여 Contact At에 카메라와 눈을 맞춘다.
    // 게임 BigEyesHideoutPeek의 눈맞춤과 같은 시간·각도로 고개를 카메라 쪽으로 17도 꺾으며 웃고(모델에 표정이 있으면),
    // 0.67초 뒤 원래 자세로 풀린다. 그 뒤 추격은 TrailerMonster의 Rush At으로 이어 붙인다.
    [RequireComponent(typeof(TrailerMonster))]
    public sealed class TrailerEyeContact : MonoBehaviour
    {
        private const float Duration = .67f;
        private const float FadeStart = .43f;

        [SerializeField]
        private Transform _viewer;

        [SerializeField, Min(0f)]
        private float _contactAt = 1f;

        private TrailerMonster _monster;
        private Transform _head;
        private SkinnedMeshRenderer _face;
        private int _grin = -1;
        private float _enabledAt;

        private void OnEnable()
        {
            _monster = GetComponent<TrailerMonster>();
            _enabledAt = Time.time;
        }

        // 애니메이션이 자세를 정한 뒤 고개를 덧씌운다.
        private void LateUpdate()
        {
            if (_head == null && !Bind())
            {
                return;
            }

            float time = Time.time - _enabledAt - _contactAt;
            if (time < 0f || time >= Duration)
            {
                SetGrin(0f);
                return;
            }

            float weight = 1f - Ease(time, FadeStart, Duration);
            float tilt = Ease(time, 0f, .23f) * weight;
            Vector3 look = _viewer.position - _head.position;
            Quaternion aim =
                Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(0f, 0f, -17f);
            _head.rotation = Quaternion.Slerp(_head.rotation, aim, tilt);
            SetGrin(Ease(time, .10f, .39f) * weight);
        }

        private bool Bind()
        {
            var animator = _monster.Animator;
            if (animator == null)
            {
                return false;
            }

            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            _face = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            if (_face != null && _face.sharedMesh != null)
            {
                _grin = _face.sharedMesh.GetBlendShapeIndex(BigEyesHideoutPeek.EyeContactGrinShape);
            }

            return _head != null;
        }

        private void SetGrin(float weight)
        {
            if (_grin >= 0)
            {
                _face.SetBlendShapeWeight(_grin, weight * 100f);
            }
        }

        private static float Ease(float time, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, (time - start) / (end - start));
    }
}
