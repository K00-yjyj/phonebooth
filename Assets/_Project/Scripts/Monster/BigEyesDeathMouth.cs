using FactoryEscape.Audio;
using FactoryEscape.Player;
using UnityEngine;

namespace FactoryEscape.Monster
{
    public sealed class BigEyesDeathMouth : MonoBehaviour, IJumpscareShot
    {
        public const string Shape = "BigEyes_DeathJaw";

        private const float ThroatDepth = .37f;
        private const float OpeningRadiusX = .070f;
        private const float OpeningRadiusY = .055f;
        private const float ThroatRim = .102f;
        private const float FaceDistance = .35f;
        private const float ShotFieldOfView = 50f;
        private const float FramingSeconds = .28f;
        private const float SwallowSoundTime =
            BigEyesExecution.Swallow + (BigEyesExecution.Inside - BigEyesExecution.Swallow) * .42f;

        private static readonly Vector3 _faceCenter = new Vector3(0f, .095f, .20f);
        private static readonly Vector3 _mouthEntrance = new Vector3(0f, .025f, .175f);
        private static readonly Vector3 _throatEntrance = new Vector3(0f, .025f, ThroatRim);
        private static readonly Vector3 _throatBend = new Vector3(.008f, -.042f, -ThroatDepth);
        private static readonly int _worldToHeadId = Shader.PropertyToID("_WorldToHead");
        private static readonly int _mouthOpeningId = Shader.PropertyToID("_MouthOpening");
        private static readonly int _mouthCutDepthId = Shader.PropertyToID("_MouthCutDepth");
        private static readonly int _throatInteriorId = Shader.PropertyToID("_ThroatInterior");

        [SerializeField]
        private AudioClip _mouthOpenSound;

        [SerializeField]
        private AudioClip _swallowSound;

        private AudioSource _shotAudio;
        private bool _mouthOpenPlayed;
        private bool _swallowPlayed;
        private SkinnedMeshRenderer _face;
        private int _jaw;
        private Vector3 _cameraStart;
        private Quaternion _cameraRotation;
        private Transform _shotHead;
        private Vector3 _shotFace;
        private Vector3 _previousFace;
        private Quaternion _shotHeadRotation;
        private Quaternion _previousHeadRotation;
        private float _initialFieldOfView;
        private bool _settlingIntoShot;
        private Vector3 _mouth;
        private Vector3 _inside;
        private Vector3 _throatTarget;
        private Material _faceMaterial;
        private Material _throatMaterial;
        private Mesh _throatMesh;
        private MeshRenderer _throat;
        private Transform _worldHead;
        private Transform _worldSpine;
        private Transform _worldHips;
        private Quaternion _worldHeadRest;
        private Vector3 _worldHeadRestPosition;
        private Quaternion _worldSpineRest;
        private Vector3 _worldHipsRestPosition;
        private bool _worldPoseApplied;
        private bool _hideoutPoseApplied;
        private LimbPose _leftArm;
        private LimbPose _rightArm;
        private LimbPose _leftLeg;
        private LimbPose _rightLeg;
        private Material _worldFaceMaterial;

        private struct LimbPose
        {
            private readonly Transform _upper;
            private readonly Transform _lower;
            internal Transform End { get; }
            private Quaternion _upperRest;
            private Quaternion _lowerRest;
            private Quaternion _endRest;

            internal LimbPose(
                Animator animator,
                HumanBodyBones upper,
                HumanBodyBones lower,
                HumanBodyBones end
            )
            {
                _upper = animator.GetBoneTransform(upper);
                _lower = animator.GetBoneTransform(lower);
                End = animator.GetBoneTransform(end);
                _upperRest = Quaternion.identity;
                _lowerRest = Quaternion.identity;
                _endRest = Quaternion.identity;
            }

            internal void ReachWithHand(Vector3 target, Vector3 elbowDirection, float weight)
            {
                Vector3 palmDirection = (target - _upper.position).normalized;
                Solve(target - palmDirection * .085f, elbowDirection, weight);
                Quaternion grasp = Quaternion.FromToRotation(End.up, palmDirection);
                End.rotation = Quaternion.Slerp(Quaternion.identity, grasp, weight) * End.rotation;
            }

            internal void PlaceFoot(
                Vector3 position,
                Quaternion rotation,
                Vector3 kneeDirection,
                float weight
            )
            {
                Solve(position, kneeDirection, weight);
                End.rotation = Quaternion.Slerp(End.rotation, rotation, weight);
            }

            private void Solve(Vector3 target, Vector3 bendDirection, float weight)
            {
                _upperRest = _upper.localRotation;
                _lowerRest = _lower.localRotation;
                _endRest = End.localRotation;
                Vector3 start = _upper.position;
                Vector3 upperSegment = _lower.position - start;
                float upperLength = upperSegment.magnitude;
                float lowerLength = Vector3.Distance(End.position, _lower.position);
                Vector3 offset = target - start;
                Vector3 direction = offset.normalized;
                float distance = Mathf.Clamp(
                    offset.magnitude,
                    Mathf.Abs(upperLength - lowerLength) + .005f,
                    upperLength + lowerLength - .005f
                );
                float along =
                    (upperLength * upperLength + distance * distance - lowerLength * lowerLength)
                    / (2f * distance);
                float bend = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                Vector3 joint =
                    start
                    + direction * along
                    + Vector3.ProjectOnPlane(bendDirection, direction).normalized * bend;
                Vector3 end = start + direction * distance;
                Quaternion upperRotation = Quaternion.FromToRotation(upperSegment, joint - start);
                _upper.rotation =
                    Quaternion.Slerp(Quaternion.identity, upperRotation, weight) * _upper.rotation;
                Quaternion lowerRotation = Quaternion.FromToRotation(
                    End.position - _lower.position,
                    end - _lower.position
                );
                _lower.rotation =
                    Quaternion.Slerp(Quaternion.identity, lowerRotation, weight) * _lower.rotation;
            }

            internal void Restore()
            {
                _upper.localRotation = _upperRest;
                _lower.localRotation = _lowerRest;
                End.localRotation = _endRest;
            }
        }

        private void Update() => RestoreWorldPose();

        private void BeginWorldPose()
        {
            if (_worldHead == null)
            {
                var animator = GetComponent<Animator>();
                _worldHead = animator.GetBoneTransform(HumanBodyBones.Head);
                _worldSpine = animator.GetBoneTransform(HumanBodyBones.Spine);
                _worldHips = animator.GetBoneTransform(HumanBodyBones.Hips);
                _leftArm = new LimbPose(
                    animator,
                    HumanBodyBones.LeftUpperArm,
                    HumanBodyBones.LeftLowerArm,
                    HumanBodyBones.LeftHand
                );
                _rightArm = new LimbPose(
                    animator,
                    HumanBodyBones.RightUpperArm,
                    HumanBodyBones.RightLowerArm,
                    HumanBodyBones.RightHand
                );
                _leftLeg = new LimbPose(
                    animator,
                    HumanBodyBones.LeftUpperLeg,
                    HumanBodyBones.LeftLowerLeg,
                    HumanBodyBones.LeftFoot
                );
                _rightLeg = new LimbPose(
                    animator,
                    HumanBodyBones.RightUpperLeg,
                    HumanBodyBones.RightLowerLeg,
                    HumanBodyBones.RightFoot
                );
                CacheFace();
            }

            _worldSpineRest = _worldSpine.localRotation;
            _worldHipsRestPosition = _worldHips.localPosition;
            _worldHeadRest = _worldHead.localRotation;
            _worldHeadRestPosition = _worldHead.localPosition;
            _worldPoseApplied = true;
        }

        internal void PoseHideoutExecution(
            float time,
            BigEyesExecution execution,
            Vector3 head,
            Vector3 chest,
            Vector3 leftShoulder,
            Vector3 rightShoulder
        )
        {
            BeginWorldPose();
            float biteTime = execution.BiteTime(time);
            float recover =
                1f
                - BigEyesExecution.Ease(biteTime, BigEyesExecution.Release, BigEyesExecution.End);
            float grip =
                BigEyesExecution.Ease(
                    time,
                    BigEyesExecution.GrabStart,
                    BigEyesExecution.GrabContact
                )
                * (
                    1f
                    - BigEyesExecution.Ease(
                        biteTime,
                        BigEyesExecution.Release - .10f,
                        BigEyesExecution.Release + .14f
                    )
                );
            float lunge = BigEyesExecution.Ease(
                biteTime,
                BigEyesExecution.BiteLunge,
                BigEyesExecution.BiteContact
            );
            float close = BigEyesExecution.Ease(
                biteTime,
                BigEyesExecution.BiteContact + .015f,
                BigEyesExecution.BiteContact + .19f
            );
            float open = BigEyesExecution.Ease(
                biteTime,
                BigEyesExecution.BiteWindup,
                BigEyesExecution.BiteLunge
            );
            float jaw = open * (1f - .71f * close) * recover;

            Vector3 lookAt = Vector3.Lerp(head, chest, .16f);
            Vector3 forward = Vector3
                .ProjectOnPlane(lookAt - transform.position, Vector3.up)
                .normalized;
            if (forward == Vector3.zero)
            {
                forward = execution.Facing;
            }

            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float pull = BigEyesExecution.Ease(
                time,
                BigEyesExecution.GrabContact,
                execution.FromBarrel ? BigEyesExecution.BarrelPullEnd : BigEyesExecution.PullEnd
            );
            Vector3 collar = Vector3.Lerp(chest, head, .27f) - forward * .06f;
            if (execution.FromBarrel)
            {
                collar = (leftShoulder + rightShoulder) * .5f;
            }
            PoseHideoutStance(
                time,
                collar,
                forward,
                right,
                grip,
                pull,
                lunge,
                recover,
                execution.FromBarrel
            );

            float windup = open * (1f - lunge);
            Quaternion aim =
                Quaternion.LookRotation(lookAt - _worldHead.position + forward * .35f, Vector3.up)
                * Quaternion.Euler(-28f * windup + 18f * lunge, 0f, 0f);
            float track = BigEyesExecution.Ease(time, .15f, BigEyesExecution.GrabContact);
            _worldHead.rotation = Quaternion.Slerp(_worldHead.rotation, aim, track * recover);

            // Bring the mouth around the top of the helmet, then close as the jaw settles onto it.
            Vector3 mouthTarget = head + Vector3.up * (.11f - .04f * close) - forward * .105f;
            Vector3 mouthReach = mouthTarget - _worldHead.TransformPoint(_mouthEntrance);
            _worldHead.position +=
                (
                    Vector3.ClampMagnitude(mouthReach, .40f) * lunge
                    - forward * (.06f * windup)
                    + Vector3.up * (.045f * windup)
                ) * recover;

            float leftGrip =
                grip
                * BigEyesExecution.Ease(
                    time,
                    BigEyesExecution.GrabStart + .06f,
                    BigEyesExecution.GrabContact
                );
            if (execution.FromBarrel)
            {
                Vector3 palmOffset = Vector3.up * .07f - forward * .07f;
                _rightArm.ReachWithHand(leftShoulder + palmOffset, right + Vector3.up, grip);
                _leftArm.ReachWithHand(rightShoulder + palmOffset, -right + Vector3.up, leftGrip);
            }
            else
            {
                _rightArm.ReachWithHand(collar + right * .17f, right - Vector3.up * 1.4f, grip);
                _leftArm.ReachWithHand(collar - right * .17f, -right - Vector3.up * 1.4f, leftGrip);
            }
            _hideoutPoseApplied = true;

            SetWeight(_jaw, jaw * 150f);
            if (_throat == null && open > 0f && _worldFaceMaterial == null)
            {
                _worldFaceMaterial = _face.sharedMaterial;
                CreateThroat(_worldHead);
            }
            if (_faceMaterial != null)
            {
                _faceMaterial.SetMatrix(_worldToHeadId, _worldHead.worldToLocalMatrix);
                if (_face.sharedMaterial != _faceMaterial)
                {
                    _face.sharedMaterial = _faceMaterial;
                }
                UpdateThroat(jaw, 1.30f);
            }
        }

        private void PoseHideoutStance(
            float time,
            Vector3 collar,
            Vector3 forward,
            Vector3 right,
            float grip,
            float pull,
            float lunge,
            float recover,
            bool barrel
        )
        {
            Vector3 frontFoot = _rightLeg.End.position;
            Vector3 backFoot = _leftLeg.End.position;
            Quaternion frontRotation = _rightLeg.End.rotation;
            Quaternion backRotation = _leftLeg.End.rotation;

            float step = BigEyesExecution.Ease(time, .14f, BigEyesExecution.GrabContact - .08f);
            float lead = step * recover;
            frontFoot += forward * (.24f * lead) + Vector3.up * (.07f * Mathf.Sin(step * Mathf.PI));
            backFoot -= forward * (.08f * lead);

            // Shift the whole body over the lead foot while the knee and ankle keep the stance supported.
            Vector3 reach = collar - (_worldSpine.position + Vector3.up * .29f);
            float weightShift = Mathf.Clamp(
                Vector3.Dot(reach, forward) - (barrel ? .28f : .32f),
                0f,
                barrel ? .58f : .36f
            );
            float brace = BigEyesExecution.Ease(pull, .10f, barrel ? .76f : .85f) * grip;
            float bend = barrel
                ? Mathf.Clamp(reach.y * .65f, -.06f, .26f)
                : Mathf.Clamp(reach.y * .25f, -.10f, .045f);
            _worldHips.position +=
                forward
                    * (weightShift * grip - (barrel ? .12f : .08f) * brace + .06f * lunge * recover)
                + Vector3.up * ((bend - .045f) * grip - (barrel ? .11f : .07f) * brace);
            float hinge =
                ((barrel ? 20f : 13f) * grip * (1f - (barrel ? .75f : .60f) * pull) + 11f * lunge)
                * recover;
            _worldSpine.rotation = Quaternion.AngleAxis(hinge, right) * _worldSpine.rotation;

            float footWeight = Mathf.Max(lead, grip);
            _rightLeg.PlaceFoot(frontFoot, frontRotation, forward + right * .12f, footWeight);
            _leftLeg.PlaceFoot(backFoot, backRotation, forward - right * .12f, footWeight);
        }

        internal Vector3 PoseWorldExecution(float time, BigEyesExecution execution)
        {
            BeginWorldPose();

            float recover =
                1f - BigEyesExecution.Ease(time, BigEyesExecution.Release, BigEyesExecution.End);
            float lean =
                BigEyesExecution.Ease(time, BigEyesExecution.Swallow, BigEyesExecution.BiteContact)
                * recover;
            Vector3 facing = execution.Facing;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            _worldSpine.rotation = Quaternion.AngleAxis(24f * lean, right) * _worldSpine.rotation;
            Quaternion look =
                Quaternion.LookRotation(facing, Vector3.up) * Quaternion.Euler(29f * lean, 0f, 0f);
            float turn = execution.FromHideout ? BigEyesExecution.Ease(time, .31f, 1.04f) : 1f;
            _worldHead.rotation = Quaternion.Slerp(_worldHead.rotation, look, recover * turn);
            _worldHead.position += facing * (.065f * lean) - Vector3.up * (.055f * lean);

            float jaw = BigEyesExecution.Ease(time, BigEyesExecution.Stare, BigEyesExecution.Open);
            float bite = BigEyesExecution.Ease(
                time,
                BigEyesExecution.BiteContact - .07f,
                BigEyesExecution.BiteContact + .09f
            );
            float loosen = BigEyesExecution.Ease(
                time,
                BigEyesExecution.Release - .10f,
                BigEyesExecution.Release
            );
            jaw *= (1f - .42f * bite + .12f * loosen) * recover;
            SetWeight(_jaw, jaw * 100f);
            return _worldHead.TransformPoint(_mouthEntrance);
        }

        internal void ClearWorldExecution()
        {
            RestoreWorldPose();
            if (_worldHead != null)
            {
                SetWeight(_jaw, 0f);
                UpdateThroat(0f);
                if (_worldFaceMaterial != null)
                {
                    _face.sharedMaterial = _worldFaceMaterial;
                }
            }
        }

        private void RestoreWorldPose()
        {
            if (_hideoutPoseApplied)
            {
                _leftArm.Restore();
                _rightArm.Restore();
                _leftLeg.Restore();
                _rightLeg.Restore();
                _worldHips.localPosition = _worldHipsRestPosition;
                _hideoutPoseApplied = false;
            }

            if (_worldPoseApplied)
            {
                _worldSpine.localRotation = _worldSpineRest;
                _worldHead.localRotation = _worldHeadRest;
                _worldHead.localPosition = _worldHeadRestPosition;
                _worldPoseApplied = false;
            }
        }

        private void CacheFace()
        {
            _face = GetComponentInChildren<SkinnedMeshRenderer>();
            _jaw = _face.sharedMesh.GetBlendShapeIndex(Shape);
        }

        public void Frame(Camera camera, Vector3 eye, Quaternion view, Transform previousHead)
        {
            var animator = GetComponent<Animator>();
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            animator.enabled = false;
            CacheFace();
            SetWeight(_jaw, 0f);
            SetWeight(_face.sharedMesh.GetBlendShapeIndex(BigEyesHideoutPeek.BlinkShape), 0f);
            SetWeight(_face.sharedMesh.GetBlendShapeIndex(BigEyesHideoutPeek.LeftGrinShape), 0f);
            SetWeight(_face.sharedMesh.GetBlendShapeIndex(BigEyesHideoutPeek.RightGrinShape), 0f);

            Vector3 forward = view * Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < .0001f)
            {
                forward = Vector3.Cross(view * Vector3.right, Vector3.up);
            }

            _cameraStart = eye;
            _cameraRotation = Quaternion.LookRotation(forward, Vector3.up);
            _shotHead = head;
            _shotHeadRotation = Quaternion.LookRotation(-forward, Vector3.up);
            _shotFace = eye + forward.normalized * FaceDistance;
            _initialFieldOfView = camera.fieldOfView;
            _settlingIntoShot = previousHead != null;
            _previousFace = _shotFace;
            _previousHeadRotation = _shotHeadRotation;
            if (_settlingIntoShot)
            {
                _previousFace = previousHead.TransformPoint(_faceCenter);
                _previousHeadRotation = previousHead.rotation;
            }
            else
            {
                transform.rotation = _shotHeadRotation;
            }

            PositionShotHead(_settlingIntoShot ? 0f : 1f, camera);
            CreateThroat(head);
            camera.transform.SetPositionAndRotation(eye, _cameraRotation);

            if (_mouthOpenSound != null || _swallowSound != null)
            {
                var audioObject = new GameObject("BigEyes execution audio");
                audioObject.transform.SetParent(transform, false);
                _shotAudio = audioObject.AddComponent<AudioSource>();
                _shotAudio.playOnAwake = false;
                _shotAudio.spatialBlend = 0f;
                _shotAudio.ignoreListenerPause = true;
                audioObject.AddComponent<AudioVolumeBinding>();
            }
        }

        private void PositionShotHead(float blend, Camera camera)
        {
            _shotHead.rotation = Quaternion.Slerp(_previousHeadRotation, _shotHeadRotation, blend);
            Vector3 face = Vector3.Lerp(_previousFace, _shotFace, blend);
            transform.position += face - _shotHead.TransformPoint(_faceCenter);
            _mouth = _shotHead.TransformPoint(_mouthEntrance);
            _inside = _shotHead.TransformPoint(new Vector3(.005f, -.003f, -.18f));
            _throatTarget = _shotHead.TransformPoint(_throatEntrance + _throatBend);
            camera.fieldOfView = Mathf.Lerp(_initialFieldOfView, ShotFieldOfView, blend);
            if (_faceMaterial != null)
            {
                _faceMaterial.SetMatrix(_worldToHeadId, _shotHead.worldToLocalMatrix);
            }
        }

        public float BackgroundVolume(float time)
        {
            float open =
                _mouthOpenSound != null
                    ? CueEnvelope(time, BigEyesExecution.Stare, _mouthOpenSound.length)
                    : 0f;
            float swallow =
                _swallowSound != null
                    ? CueEnvelope(time, SwallowSoundTime, _swallowSound.length)
                    : 0f;
            return 1f - Mathf.Max(.66f * open, .64f * swallow);
        }

        private static float CueEnvelope(float time, float start, float length) =>
            Ease(time, start - .09f, start)
            * (1f - Ease(time, start + length - .04f, start + length + .10f));

        public float Apply(float time, Camera camera)
        {
            if (_settlingIntoShot)
            {
                PositionShotHead(Ease(time, 0f, FramingSeconds), camera);
                _settlingIntoShot = time < FramingSeconds;
            }

            float opening = Ease(time, BigEyesExecution.Stare, BigEyesExecution.Open);
            SetWeight(_jaw, 100f * opening);
            UpdateThroat(opening);
            PlayShotSound(_mouthOpenSound, BigEyesExecution.Stare, time, ref _mouthOpenPlayed);
            PlayShotSound(_swallowSound, SwallowSoundTime, time, ref _swallowPlayed);
            if (time < BigEyesExecution.Swallow)
            {
                return 0f;
            }

            float travel = Ease(time, BigEyesExecution.Swallow, BigEyesExecution.Inside);
            Vector3 position = Vector3.Lerp(
                Vector3.Lerp(_cameraStart, _mouth, travel),
                Vector3.Lerp(_mouth, _inside, travel),
                travel
            );
            Vector3 aim = Vector3.Lerp(_mouth, _throatTarget, Ease(travel, 0f, .62f));
            Quaternion look = Quaternion.LookRotation(aim - position, Vector3.up);
            camera.transform.SetPositionAndRotation(
                position,
                Quaternion.Slerp(_cameraRotation, look, Ease(travel, 0f, .34f))
            );

            return Ease(travel, .79f, 1f);
        }

        private void PlayShotSound(AudioClip clip, float cueTime, float time, ref bool played)
        {
            if (played || clip == null || _shotAudio == null || time <= cueTime)
            {
                return;
            }

            played = true;
            float elapsed = time - cueTime;
            if (elapsed < clip.length)
            {
                _shotAudio.clip = clip;
                _shotAudio.timeSamples = Mathf.Min(
                    (int)(elapsed * clip.frequency),
                    clip.samples - 1
                );
                _shotAudio.Play();
            }
        }

        private void CreateThroat(Transform head)
        {
            var shader = Resources.Load<Shader>("BigEyesThroat");
            if (shader == null)
            {
                return;
            }

            _faceMaterial = new Material(_face.sharedMaterial) { shader = shader };
            _faceMaterial.SetMatrix(_worldToHeadId, head.worldToLocalMatrix);
            _faceMaterial.SetFloat(_mouthCutDepthId, ThroatRim);
            _face.sharedMaterial = _faceMaterial;

            var throat = new GameObject("BigEyes throat", typeof(MeshFilter), typeof(MeshRenderer));
            throat.layer = _face.gameObject.layer;
            throat.transform.SetParent(head, false);
            throat.transform.localPosition = _throatEntrance;
            _throatMesh = CreateThroatMesh();
            throat.GetComponent<MeshFilter>().sharedMesh = _throatMesh;
            _throatMaterial = new Material(shader);
            _throatMaterial.SetFloat(_throatInteriorId, 1f);
            _throat = throat.GetComponent<MeshRenderer>();
            _throat.sharedMaterial = _throatMaterial;
            _throat.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _throat.enabled = false;
        }

        private void UpdateThroat(float jawOpening, float apertureScale = 1f)
        {
            if (_throat == null)
            {
                return;
            }

            float opening = Ease(jawOpening, .30f, .96f) * apertureScale;
            _throat.enabled = opening > 0f;
            _throat.transform.localScale = new Vector3(opening, opening, 1f);
            _faceMaterial.SetVector(
                _mouthOpeningId,
                new Vector4(
                    _throatEntrance.x,
                    _throatEntrance.y,
                    OpeningRadiusX * opening,
                    OpeningRadiusY * opening
                )
            );
        }

        private static Mesh CreateThroatMesh()
        {
            const int Rings = 16;
            const int Sides = 40;
            const int Stride = Sides + 1;
            var points = new Vector3[(Rings + 1) * Stride + 1];
            var uv = new Vector2[points.Length];
            var triangles = new int[Rings * Sides * 6 + Sides * 3];
            int triangle = 0;
            for (int ring = 0; ring <= Rings; ring++)
            {
                float depth = (float)ring / Rings;
                Vector3 center = Vector3.Scale(
                    _throatBend,
                    new Vector3(depth, depth * depth, depth)
                );
                float taper = Mathf.Lerp(1f, .29f, Mathf.Pow(depth, .78f));
                for (int side = 0; side <= Sides; side++)
                {
                    float turn = (float)side / Sides;
                    float angle = turn * Mathf.PI * 2f;
                    float ripples = 1f + .065f * depth * Mathf.Sin(angle * 4f + depth * 12f);
                    int i = ring * Stride + side;
                    points[i] =
                        center
                        + new Vector3(
                            Mathf.Cos(angle) * (OpeningRadiusX + .002f),
                            Mathf.Sin(angle) * (OpeningRadiusY + .002f),
                            0f
                        ) * (taper * ripples);
                    uv[i] = new Vector2(turn, depth);
                    if (ring < Rings && side < Sides)
                    {
                        // Wind the triangles toward the lumen.
                        triangles[triangle++] = i;
                        triangles[triangle++] = i + 1;
                        triangles[triangle++] = i + Stride;
                        triangles[triangle++] = i + 1;
                        triangles[triangle++] = i + Stride + 1;
                        triangles[triangle++] = i + Stride;
                    }
                }
            }

            int back = points.Length - 1;
            points[back] = _throatBend;
            uv[back] = new Vector2(.5f, 1f);
            for (int side = 0; side < Sides; side++)
            {
                int i = Rings * Stride + side;
                triangles[triangle++] = i;
                triangles[triangle++] = i + 1;
                triangles[triangle++] = back;
            }

            var mesh = new Mesh
            {
                name = "BigEyes throat",
                vertices = points,
                uv = uv,
                triangles = triangles,
            };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void OnDestroy()
        {
            Destroy(_throatMesh);
            Destroy(_throatMaterial);
            Destroy(_faceMaterial);
        }

        private void SetWeight(int index, float value)
        {
            if (index >= 0)
            {
                _face.SetBlendShapeWeight(index, value);
            }
        }

        private static float Ease(float time, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));
    }
}
