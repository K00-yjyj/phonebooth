using UnityEngine;

namespace FactoryEscape.Telephone
{
    // Lives beside the humanoid Animator so Unity invokes OnAnimatorIK.
    public sealed class TelephoneCallPose : MonoBehaviour
    {
        private Animator _animator;
        private Transform _head;
        private Transform _hand;
        private Transform _receiver;
        private Quaternion _headFrameOffset;
        private Quaternion _handFrameOffset;
        private Quaternion _ikRotationOffset;
        private bool _calibrateHandRotation;
        private Vector3 _gripOffset;
        private Vector3 _earpieceOffset;
        private Vector3 _handTarget;
        private Quaternion _handRotation;
        private Quaternion _receiverRotation;
        private AnimatorCullingMode _previousCulling;
        private float _weight;
        private bool _overridingCulling;
        private readonly Transform[] _fingers = new Transform[6];
        private readonly Vector3[] _curlAxes = new Vector3[6];
        private readonly Quaternion[] _fingerRestRotations = new Quaternion[6];

        private static readonly HumanBodyBones[] _gripBones =
        {
            HumanBodyBones.RightIndexProximal,
            HumanBodyBones.RightIndexIntermediate,
            HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightRingProximal,
            HumanBodyBones.RightRingIntermediate,
            HumanBodyBones.RightRingDistal,
        };

        public bool BeginHold(Transform receiver, Transform grip, Transform earpiece)
        {
            _animator = GetComponent<Animator>();
            if (_animator == null || !_animator.isHuman)
            {
                return false;
            }

            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            var index = _animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var ring = _animator.GetBoneTransform(HumanBodyBones.RightRingProximal);
            if (_head == null || _hand == null || index == null || ring == null)
            {
                return false;
            }

            _receiver = receiver;
            _calibrateHandRotation = true;
            _gripOffset = receiver.InverseTransformPoint(grip.position);
            _earpieceOffset = receiver.InverseTransformPoint(earpiece.position);
            for (int i = 0; i < _gripBones.Length; i++)
            {
                _fingers[i] = _animator.GetBoneTransform(_gripBones[i]);
            }
            if (!_overridingCulling)
            {
                _previousCulling = _animator.cullingMode;
                _overridingCulling = true;
            }
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            enabled = true;
            return true;
        }

        public void EndHold(Transform receiver)
        {
            if (_receiver == receiver)
            {
                _receiver = null;
            }
        }

        public void AlignReceiver()
        {
            if (_receiver == null || _hand == null || _calibrateHandRotation)
            {
                return;
            }

            _receiver.SetPositionAndRotation(
                _hand.position - _receiverRotation * _gripOffset,
                _receiverRotation
            );
        }

        private void Update()
        {
            _weight = Mathf.MoveTowards(_weight, _receiver != null ? 1f : 0f, Time.deltaTime * 6f);
            if (_weight <= 0f && (_animator == null || !_animator.isActiveAndEnabled))
            {
                RestoreCulling();
                enabled = false;
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null || layerIndex != 0)
            {
                return;
            }

            if (_calibrateHandRotation)
            {
                // Late join transforms settle before this evaluated animation pose.
                // Capturing world bone frames in BeginHold can use the spawn pose instead.
                _headFrameOffset = Quaternion.Inverse(_head.rotation) * transform.rotation;
                Vector3 fingerDirection =
                    (_fingers[0].position + _fingers[3].position) * .5f - _hand.position;
                Vector3 palmNormal = Vector3.Cross(
                    _fingers[0].position - _hand.position,
                    _fingers[3].position - _hand.position
                );
                _handFrameOffset =
                    Quaternion.Inverse(Quaternion.LookRotation(fingerDirection, palmNormal))
                    * _hand.rotation;
                for (int i = 0; i < _fingers.Length; i++)
                {
                    var bone = _fingers[i];
                    if (bone != null)
                    {
                        _fingerRestRotations[i] = bone.localRotation;
                        _curlAxes[i] = bone.InverseTransformDirection(
                            Vector3.Cross(fingerDirection, palmNormal).normalized
                        );
                    }
                }
                // Humanoid IK uses a different rotation frame from the imported wrist bone.
                _ikRotationOffset =
                    Quaternion.Inverse(_hand.rotation)
                    * _animator.GetIKRotation(AvatarIKGoal.RightHand);
                _calibrateHandRotation = false;
            }

            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _weight);
            _animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _weight);
            _animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, _weight * .8f);
            if (_weight <= 0f)
            {
                if (_receiver == null)
                {
                    RestoreCulling();
                    enabled = false;
                }
                return;
            }

            UpdateTargets();
            _animator.SetIKPosition(AvatarIKGoal.RightHand, _handTarget);
            _animator.SetIKRotation(AvatarIKGoal.RightHand, _handRotation * _ikRotationOffset);
            _animator.SetIKHintPosition(
                AvatarIKHint.RightElbow,
                _head.position + transform.rotation * new Vector3(.32f, -.45f, .16f)
            );
        }

        private void LateUpdate()
        {
            if (_hand != null && _weight > 0f)
            {
                _hand.rotation = Quaternion.Slerp(_hand.rotation, _handRotation, _weight);
            }
            // Some clips do not key fingers. Use the captured pose instead of accumulating curls.
            for (int i = 0; i < _fingers.Length; i++)
            {
                if (_fingers[i] != null)
                {
                    float angle = i % 3 == 1 ? 65f : 40f;
                    _fingers[i].localRotation =
                        _fingerRestRotations[i]
                        * Quaternion.AngleAxis(angle * _weight, _curlAxes[i]);
                }
            }
        }

        private void UpdateTargets()
        {
            Quaternion headFrame = _head.rotation * _headFrameOffset;
            Vector3 ear = _head.position + headFrame * new Vector3(.13f, .045f, .015f);
            // The model anchor keeps the enlarged handset's speaker against the ear.
            _receiverRotation = headFrame * Quaternion.Euler(0f, -90f, -12f);
            Vector3 receiverPosition = ear - _receiverRotation * _earpieceOffset;
            _handTarget = receiverPosition + _receiverRotation * _gripOffset;
            _handRotation =
                Quaternion.LookRotation(headFrame * Vector3.up, headFrame * Vector3.left)
                * _handFrameOffset;
        }

        private void RestoreCulling()
        {
            if (_overridingCulling && _animator != null)
            {
                _animator.cullingMode = _previousCulling;
                _overridingCulling = false;
            }
        }

        private void OnDisable()
        {
            _receiver = null;
            _weight = 0f;
            RestoreCulling();
        }
    }
}
