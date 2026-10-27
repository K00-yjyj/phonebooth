using UnityEngine;

namespace FactoryEscape.Player
{
    // 다른 플레이어가 PDA를 꺼내 들면 왼손으로 쥔 자세를 만든다. Unity가 OnAnimatorIK를 호출하도록 Animator 옆에 붙는다.
    // PdaRemoteEquipment는 플레이어 아래의 PdaSocket에 PDA 본체를 붙이고, 이 컴포넌트는 소켓을 가슴 앞에 둔다.
    public sealed class PdaHoldPose : MonoBehaviour
    {
        private const string SocketName = "PdaSocket";

        // PDA 화면을 눈 쪽으로 눕히는 각도.
        private const float HoldTilt = 45f;

        // PDA를 꺼내고 넣는 동안(PdaRemotePose 0.28초) 왼손이 따라붙고 떨어지는 시간.
        private const float BlendSeconds = 0.2f;

        // 가슴 기준 PDA 위치. 축은 몸 방향이다.
        private static readonly Vector3 _holdOffset = new Vector3(-0.05f, -0.2f, 0.35f);

        // 왼손이 쥐는 PDA 모델 기준 지점(왼쪽 손잡이).
        private static readonly Vector3 _gripPoint = new Vector3(-0.165f, -0.007f, 0.003f);

        // 팔꿈치를 몸 왼쪽 아래로 빼서 팔이 몸통을 뚫지 않게 한다. 가슴 기준, 몸 방향 축.
        private static readonly Vector3 _elbowHint = new Vector3(-0.35f, -0.3f, -0.1f);

        private Animator _animator;
        private Transform _body;
        private Transform _chest;
        private Transform _socket;
        private float _weight;

        public void Bind(Transform body)
        {
            _animator = GetComponent<Animator>();
            _body = body;
            _chest = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (_chest == null)
            {
                _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
            }

            _socket = new GameObject(SocketName).transform;
            _socket.SetParent(body, false);
        }

        // 몸이 숙이거나 앉아도 PDA가 가슴 앞에 오고, 화면은 몸 방향 기준으로 세운다.
        private void LateUpdate()
        {
            if (_socket == null || _chest == null)
            {
                return;
            }

            _socket.SetPositionAndRotation(
                _chest.position + _body.rotation * _holdOffset,
                _body.rotation * Quaternion.Euler(HoldTilt, 0f, 0f)
            );
        }

        // 본체가 꺼내고 넣는 동안 움직이므로 소켓이 아니라 본체를 따라간다.
        // 본체가 꺼지면(넣기 완료·사망) 손을 풀고, 들고 있지 않을 때는 다른 IK를 덮어쓰지 않는다.
        private void OnAnimatorIK(int layerIndex)
        {
            if (_socket == null || _chest == null || layerIndex != 0)
            {
                return;
            }

            Transform pda = _socket.childCount > 0 ? _socket.GetChild(0) : null;
            bool holding = pda != null && pda.gameObject.activeInHierarchy;
            float previousWeight = _weight;
            float targetWeight = holding ? 1f : 0f;
            _weight = Mathf.MoveTowards(_weight, targetWeight, Time.deltaTime / BlendSeconds);
            if (pda == null)
            {
                _weight = 0f;
            }
            if (_weight <= 0f && previousWeight <= 0f)
            {
                return;
            }

            _animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, _weight);
            _animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, _weight);
            if (_weight <= 0f)
            {
                return;
            }

            _animator.SetIKPosition(AvatarIKGoal.LeftHand, pda.TransformPoint(_gripPoint));
            _animator.SetIKHintPosition(
                AvatarIKHint.LeftElbow,
                _chest.position + _body.rotation * _elbowHint
            );
        }
    }
}
