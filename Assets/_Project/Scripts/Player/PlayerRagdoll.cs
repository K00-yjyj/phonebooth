using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Player
{
    public sealed class PlayerRagdoll : MonoBehaviour
    {
        private const float CarryHeight = 1.3f;
        private const float CarryForward = 0.7f;
        private const float ColliderLengthRatio = 0.68f;
        private const float KickImpulse = 0.65f;
        private const float KickLift = 0.08f;
        private const float KickCooldown = 0.35f;
        private const float JointProjectionDistance = 0.02f;
        private const float JointProjectionAngle = 10f;

        // 걷거나 뛰며 한 물리 프레임에 벌어질 수 없는 거리. 이보다 멀면 운반자가 순간 이동한 것으로 본다.
        private const float CarrierTeleportDistance = 3f;

        private static readonly (HumanBodyBones Bone, HumanBodyBones Child)[] _segments =
        {
            (HumanBodyBones.Hips, HumanBodyBones.Spine),
            (HumanBodyBones.Spine, HumanBodyBones.Chest),
            (HumanBodyBones.Chest, HumanBodyBones.Neck),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
        };

        private readonly Dictionary<HumanBodyBones, Rigidbody> _bodies = new();
        private Animator _animator;
        private CharacterController _characterController;
        private SkinnedMeshRenderer[] _renderers;
        private NavMeshObstacle _obstacle;
        private Transform _carryTarget;
        private Collider _carryTargetCollider;
        private float _carryTorsoLength;
        private Quaternion _chestCarryRotation;
        private Quaternion _hipsCarryRotation;
        private float _nextKickTime;
        private bool _active;
        private bool _staged;
        private Transform _visualRoot;
        private Vector3 _visualPosition;
        private Quaternion _visualRotation;
        private Transform _leftLeg;
        private Transform _rightLeg;
        private Transform _leftShin;
        private Transform _rightShin;
        private Quaternion _leftLegRest;
        private Quaternion _rightLegRest;
        private Quaternion _leftShinRest;
        private Quaternion _rightShinRest;

        internal Transform VisualRoot => _visualRoot;
        internal Transform VisualHead =>
            _animator.GetBoneTransform(HumanBodyBones.Head) ?? _visualRoot;
        internal Transform VisualChest =>
            _animator.GetBoneTransform(HumanBodyBones.UpperChest)
            ?? _animator.GetBoneTransform(HumanBodyBones.Chest)
            ?? VisualHead;
        internal Transform VisualHips =>
            _animator.GetBoneTransform(HumanBodyBones.Hips) ?? _visualRoot;
        internal Transform VisualLeftShoulder =>
            _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        internal Transform VisualRightShoulder =>
            _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);

        public bool IsCarried => _carryTarget != null;
        public Transform DraggedBodyTransform => GetBody(HumanBodyBones.Chest)?.transform;

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>(true);
            _visualRoot = _animator != null ? _animator.transform : null;
            _characterController = GetComponent<CharacterController>();
            _renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            _obstacle = GetComponent<NavMeshObstacle>();
        }

        private void FixedUpdate()
        {
            if (_carryTarget == null)
            {
                return;
            }

            Rigidbody chest = GetBody(HumanBodyBones.Chest);
            Rigidbody hips = GetBody(HumanBodyBones.Hips);
            if (chest == null || hips == null)
            {
                return;
            }

            GetCarryPoints(out Vector3 chestPoint, out Vector3 hipsPoint);
            // 운반자가 엘리베이터로 순간 이동하면 몸 전체를 한 번에 따라 옮긴다.
            // 가슴·골반만 끌려가면 팔다리가 관절에 매달려 층 사이 바닥을 뚫고 늘어난다.
            Vector3 carrierJump = chestPoint - chest.position;
            if (carrierJump.sqrMagnitude > CarrierTeleportDistance * CarrierTeleportDistance)
            {
                MoveAllBodies(carrierJump);
            }

            chest.MovePosition(chestPoint);
            hips.MovePosition(hipsPoint);
            // 위치만 옮기면 운반자가 돌 때 가슴·골반 방향이 잡은 순간에 멈춰 척추 관절이 늘어난다.
            chest.MoveRotation(_carryTarget.rotation * _chestCarryRotation);
            hips.MoveRotation(_carryTarget.rotation * _hipsCarryRotation);
        }

        internal bool Stage()
        {
            if (_visualRoot == null || _visualRoot == transform || !_animator.isHuman)
            {
                return false;
            }

            if (_active)
            {
                SetActive(false);
                foreach (Rigidbody body in _bodies.Values)
                {
                    body.isKinematic = true;
                    body.detectCollisions = false;
                }
            }

            _visualPosition = _visualRoot.localPosition;
            _visualRotation = _visualRoot.localRotation;
            _leftLeg = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _rightLeg = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _leftShin = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            _rightShin = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            _leftLegRest = _leftLeg.localRotation;
            _rightLegRest = _rightLeg.localRotation;
            _leftShinRest = _leftShin.localRotation;
            _rightShinRest = _rightShin.localRotation;
            _animator.enabled = false;
            if (_characterController != null)
            {
                _characterController.enabled = false;
            }

            _staged = true;
            return true;
        }

        internal void PoseStage(
            Vector3 position,
            Quaternion rotation,
            float knees,
            float step,
            Vector3? feetPosition,
            float chestHeight = 0f,
            float chestWeight = 0f
        )
        {
            if (!_staged)
            {
                return;
            }

            _visualRoot.SetPositionAndRotation(position, rotation);
            _leftLeg.localRotation = _leftLegRest;
            _rightLeg.localRotation = _rightLegRest;
            _leftShin.localRotation = _leftShinRest;
            _rightShin.localRotation = _rightShinRest;
            Vector3 right = _visualRoot.right;
            _leftLeg.rotation =
                Quaternion.AngleAxis(-34f * knees - step, right) * _leftLeg.rotation;
            _rightLeg.rotation =
                Quaternion.AngleAxis(-27f * knees + step, right) * _rightLeg.rotation;
            _leftShin.rotation =
                Quaternion.AngleAxis(57f * knees + Mathf.Max(0f, step), right) * _leftShin.rotation;
            _rightShin.rotation =
                Quaternion.AngleAxis(49f * knees + Mathf.Max(0f, -step), right)
                * _rightShin.rotation;

            if (feetPosition.HasValue)
            {
                // Align by the hips: some player rigs keep animated root offsets below the Animator.
                Vector3 feet = feetPosition.Value;
                Vector3 hips = VisualHips.position;
                var leftFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rightFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                float lowestFoot = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
                _visualRoot.position += new Vector3(
                    feet.x - hips.x,
                    feet.y - lowestFoot,
                    feet.z - hips.z
                );
            }

            if (chestWeight > 0f)
            {
                _visualRoot.position +=
                    Vector3.up * ((chestHeight - VisualChest.position.y) * chestWeight);
            }
        }

        internal void FinishStage()
        {
            if (!_staged)
            {
                return;
            }

            BuildBodies();
            var poses = new List<(Rigidbody Body, Vector3 Position, Quaternion Rotation)>(
                _bodies.Count
            );
            foreach (Rigidbody body in _bodies.Values)
            {
                poses.Add((body, body.transform.position, body.transform.rotation));
            }

            RestoreVisualRoot();
            SetActive(true);
            foreach (var pose in poses)
            {
                pose.Body.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
                pose.Body.position = pose.Position;
                pose.Body.rotation = pose.Rotation;
                pose.Body.linearVelocity = Vector3.zero;
                pose.Body.angularVelocity = Vector3.zero;
                pose.Body.WakeUp();
            }
        }

        private void RestoreVisualRoot()
        {
            if (_staged)
            {
                _visualRoot.SetLocalPositionAndRotation(_visualPosition, _visualRotation);
                _leftLeg.localRotation = _leftLegRest;
                _rightLeg.localRotation = _rightLegRest;
                _leftShin.localRotation = _leftShinRest;
                _rightShin.localRotation = _rightShinRest;
                _staged = false;
            }
        }

        public void SetActive(bool active)
        {
            if (_active == active)
            {
                return;
            }

            _active = active;
            if (!active)
            {
                SetCarryTarget(null);
                return;
            }

            if (_animator == null || !_animator.isHuman)
            {
                Debug.LogError(
                    "[PlayerRagdoll] Humanoid Animator가 없어 래그돌을 만들 수 없습니다.",
                    this
                );
                return;
            }

            _animator.enabled = false;
            foreach (SkinnedMeshRenderer characterRenderer in _renderers)
            {
                characterRenderer.enabled = true;
                characterRenderer.forceRenderingOff = false;
                characterRenderer.updateWhenOffscreen = true;
                characterRenderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 20f);
            }

            if (_characterController != null)
            {
                _characterController.enabled = false;
            }

            BuildBodies();
            foreach (Rigidbody body in _bodies.Values)
            {
                body.isKinematic = false;
                body.detectCollisions = true;
                body.WakeUp();
            }
        }

        // 래그돌 몸통(엉덩이)의 위치. 시체를 끌고 다녀도 실제로 쓰러져 있는 자리를 가리킨다.
        public Vector3 BodyPosition
        {
            get
            {
                Rigidbody hips = GetBody(HumanBodyBones.Hips);
                return _active && hips != null ? hips.position : transform.position;
            }
        }

        // 재세동기 부활. 뼈 물리를 멈추고 애니메이터·캐릭터 컨트롤러를 다시 켠다.
        // rootPosition을 주면(소유자만) 몸 전체를 그 자리로 옮긴 뒤 켜서, 시체가 있던 곳에서 일어나게 한다.
        public void Restore(Vector3? rootPosition)
        {
            RestoreVisualRoot();
            if (!_active)
            {
                return;
            }

            SetActive(false);
            foreach (Rigidbody body in _bodies.Values)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                body.detectCollisions = false;
            }

            if (rootPosition.HasValue)
            {
                transform.position = rootPosition.Value;
            }

            if (_animator != null)
            {
                _animator.enabled = true;
            }

            if (_characterController != null)
            {
                _characterController.enabled = true;
            }

            if (_obstacle != null)
            {
                _obstacle.enabled = false;
            }
        }

        // 엘리베이터가 칸 안의 시체를 다른 층 칸으로 옮길 때 부른다. 각 피어가 자기 래그돌에 직접 한다.
        // 루트는 끌기 때처럼 쓰러진 자리에 두고 뼈만 옮긴다. 운반 중이면 운반자를 따라가므로 건드리지 않는다.
        public void Shift(Vector3 offset)
        {
            if (!_active || IsCarried || offset == Vector3.zero)
            {
                return;
            }

            MoveAllBodies(offset);
        }

        // 보간·관절이 두 자리 사이를 잇지 않게 Rigidbody 위치로 순간 이동하고 속도를 지운다.
        private void MoveAllBodies(Vector3 offset)
        {
            foreach (Rigidbody body in _bodies.Values)
            {
                body.position += offset;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.WakeUp();
            }
        }

        public float DistanceToBody(Vector3 position)
        {
            float closest =
                _active && _bodies.Count > 0
                    ? float.PositiveInfinity
                    : Vector3.Distance(transform.position, position);
            foreach (Rigidbody body in _bodies.Values)
            {
                closest = Mathf.Min(closest, Vector3.Distance(body.position, position));
            }

            return closest;
        }

        public float DistanceToClosestGrabBody(Vector3 position)
        {
            return DistanceToBody(position);
        }

        public void SetDragTarget(Transform target)
        {
            SetCarryTarget(target);
        }

        public void SetCarryTarget(Transform target)
        {
            ReleaseCarry();
            _carryTarget = target;
            if (target == null || !_active)
            {
                if (_obstacle != null)
                {
                    _obstacle.enabled = _active;
                }

                return;
            }

            if (_obstacle != null)
            {
                _obstacle.enabled = false;
            }

            Rigidbody chest = GetBody(HumanBodyBones.Chest);
            Rigidbody hips = GetBody(HumanBodyBones.Hips);
            if (chest == null || hips == null)
            {
                return;
            }

            _carryTorsoLength = Vector3.Distance(chest.position, hips.position);
            GetCarryPoints(out Vector3 chestPoint, out Vector3 hipsPoint);
            foreach (Rigidbody body in _bodies.Values)
            {
                body.isKinematic = true;
            }

            PlaceAcrossArms(chest, hips, chestPoint, hipsPoint);
            Quaternion carrierInverse = Quaternion.Inverse(target.rotation);
            _chestCarryRotation = carrierInverse * chest.rotation;
            _hipsCarryRotation = carrierInverse * hips.rotation;
            foreach (Rigidbody body in _bodies.Values)
            {
                body.isKinematic = body == chest || body == hips;
                body.WakeUp();
            }

            _carryTargetCollider = target.GetComponent<CharacterController>();
            SetCarrierCollisionIgnored(true);
        }

        public void Nudge(Vector3 source, Vector3 playerForward)
        {
            if (!_active || IsCarried || Time.time < _nextKickTime)
            {
                return;
            }

            Rigidbody hips = GetBody(HumanBodyBones.Hips);
            if (hips == null)
            {
                return;
            }

            Vector3 away = Vector3.ProjectOnPlane(hips.position - source, Vector3.up);
            if (away.sqrMagnitude < 0.01f)
            {
                away = Vector3.ProjectOnPlane(playerForward, Vector3.up);
            }

            hips.WakeUp();
            hips.AddForce(
                (away.normalized + Vector3.up * KickLift) * KickImpulse,
                ForceMode.Impulse
            );
            _nextKickTime = Time.time + KickCooldown;
        }

        public void TryNudgeAside(Vector3 playerPosition, Vector3 playerRight)
        {
            Nudge(playerPosition, playerRight);
        }

        private void BuildBodies()
        {
            if (_bodies.Count > 0)
            {
                return;
            }

            foreach (var segment in _segments)
            {
                Transform bone = _animator.GetBoneTransform(segment.Bone);
                Transform child = _animator.GetBoneTransform(segment.Child);
                if (bone == null || child == null)
                {
                    continue;
                }

                _bodies[segment.Bone] = AddBody(
                    bone,
                    segment.Bone == HumanBodyBones.Hips ? 4f : 1.2f
                );
                AddSegmentCollider(bone, child);
            }

            AddEndBody(HumanBodyBones.Head, 1f, 0.11f);
            AddEndBody(HumanBodyBones.LeftHand, 0.4f, 0.07f);
            AddEndBody(HumanBodyBones.RightHand, 0.4f, 0.07f);
            AddEndBody(HumanBodyBones.LeftFoot, 0.7f, 0.09f);
            AddEndBody(HumanBodyBones.RightFoot, 0.7f, 0.09f);
            ConnectJoints();
            IgnoreSelfCollisions();
        }

        private Rigidbody AddBody(Transform bone, float mass)
        {
            Rigidbody body = bone.gameObject.GetComponent<Rigidbody>();
            if (body == null)
            {
                body = bone.gameObject.AddComponent<Rigidbody>();
            }

            body.mass = mass;
            body.linearDamping = 0.35f;
            body.angularDamping = 1.5f;
            body.maxAngularVelocity = 12f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            return body;
        }

        private void AddSegmentCollider(Transform bone, Transform child)
        {
            Vector3 localEnd = bone.InverseTransformPoint(child.position);
            float length = localEnd.magnitude;
            float worldLength = Vector3.Distance(bone.position, child.position);
            if (worldLength < 0.03f)
            {
                return;
            }

            CapsuleCollider collider = bone.gameObject.AddComponent<CapsuleCollider>();
            collider.direction = LargestAxis(localEnd);
            collider.center = localEnd * 0.5f;
            collider.height = length * ColliderLengthRatio;
            collider.radius = Mathf.Min(length * 0.16f, 0.11f / LargestScale(bone));
            collider.contactOffset = 0.008f;
        }

        private void AddEndBody(HumanBodyBones boneName, float mass, float radius)
        {
            Transform bone = _animator.GetBoneTransform(boneName);
            if (bone == null)
            {
                return;
            }

            _bodies[boneName] = AddBody(bone, mass);
            SphereCollider collider = bone.gameObject.AddComponent<SphereCollider>();
            collider.radius = radius / LargestScale(bone);
            collider.contactOffset = 0.008f;
        }

        private void ConnectJoints()
        {
            foreach (Rigidbody body in _bodies.Values)
            {
                Transform parent = body.transform.parent;
                Rigidbody parentBody = null;
                while (parent != null && parentBody == null)
                {
                    parentBody = parent.GetComponent<Rigidbody>();
                    parent = parent.parent;
                }

                if (parentBody == null)
                {
                    continue;
                }

                CharacterJoint joint = body.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parentBody;
                joint.enablePreprocessing = true;
                // 운반 중 빠르게 끌려가면 관절이 벌어져 팔다리가 늘어나 보이므로 허용 오차 밖이면 되돌린다.
                joint.enableProjection = true;
                joint.projectionDistance = JointProjectionDistance;
                joint.projectionAngle = JointProjectionAngle;
            }
        }

        private void PlaceAcrossArms(
            Rigidbody chest,
            Rigidbody hips,
            Vector3 chestPoint,
            Vector3 hipsPoint
        )
        {
            Quaternion rotation = Quaternion.FromToRotation(
                hips.position - chest.position,
                hipsPoint - chestPoint
            );
            Vector3 currentCenter = (chest.position + hips.position) * 0.5f;
            Vector3 desiredCenter = (chestPoint + hipsPoint) * 0.5f;
            foreach (Rigidbody body in _bodies.Values)
            {
                body.position = desiredCenter + rotation * (body.position - currentCenter);
                body.rotation = rotation * body.rotation;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.WakeUp();
            }
        }

        private void GetCarryPoints(out Vector3 chestPoint, out Vector3 hipsPoint)
        {
            Vector3 center =
                _carryTarget.position
                + _carryTarget.forward * CarryForward
                + _carryTarget.up * CarryHeight;
            Vector3 halfTorso = _carryTarget.right * (_carryTorsoLength * 0.5f);
            chestPoint = center - halfTorso;
            hipsPoint = center + halfTorso;
        }

        private void IgnoreSelfCollisions()
        {
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int first = 0; first < colliders.Length; first++)
            {
                for (int second = first + 1; second < colliders.Length; second++)
                {
                    Physics.IgnoreCollision(colliders[first], colliders[second], true);
                }
            }
        }

        private void SetCarrierCollisionIgnored(bool ignored)
        {
            if (_carryTargetCollider == null)
            {
                return;
            }

            foreach (Collider collider in GetComponentsInChildren<Collider>(true))
            {
                if (collider != _carryTargetCollider)
                {
                    Physics.IgnoreCollision(collider, _carryTargetCollider, ignored);
                }
            }
        }

        private void ReleaseCarry()
        {
            SetCarrierCollisionIgnored(false);
            _carryTargetCollider = null;
            foreach (Rigidbody body in _bodies.Values)
            {
                body.isKinematic = false;
                body.WakeUp();
            }
        }

        private Rigidbody GetBody(HumanBodyBones bone)
        {
            return _bodies.TryGetValue(bone, out Rigidbody body) ? body : null;
        }

        private static int LargestAxis(Vector3 value)
        {
            Vector3 absolute = new Vector3(
                Mathf.Abs(value.x),
                Mathf.Abs(value.y),
                Mathf.Abs(value.z)
            );
            if (absolute.x >= absolute.y && absolute.x >= absolute.z)
            {
                return 0;
            }

            return absolute.y >= absolute.z ? 1 : 2;
        }

        private static float LargestScale(Transform target)
        {
            Vector3 scale = target.lossyScale;
            return Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z), 0.0001f);
        }
    }
}
