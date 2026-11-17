using FactoryEscape.Audio;
using FactoryEscape.Hiding;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    [RequireComponent(typeof(Animator))]
    public sealed class BigEyesHideoutPeek : NetworkBehaviour
    {
        private const float WaitBeforeLean = .58f;
        private const float LeanSeconds = .67f;
        private const float PeekStart = WaitBeforeLean + LeanSeconds;

        public const float Duration = PeekStart + 5.10f;
        private const float EyeContactDuration = .67f;
        private const float EyeContactFadeStart = .43f;
        public const string BlinkShape = "BigEyes_Blink";
        public const string LeftGrinShape = "BigEyes_GrinLeft";
        public const string RightGrinShape = "BigEyes_GrinRight";
        public const string EyeContactGrinShape = "BigEyes_EyeContactGrin";

        private const float SecondBlinkStart = 1.80f;
        private const float BlinkDuration = .90f;
        private const float EyesOpenAt = SecondBlinkStart + BlinkDuration;
        private const float GrinStart = EyesOpenAt + .50f;

        private static readonly Vector3 _mouthCenter = new Vector3(0f, .025f, .175f);
        private static readonly Vector3 _faceCenter = new Vector3(0f, 0.138f, 0.204f);
        private static readonly Vector3 _eyeCenter = new Vector3(0f, .171f, .19f);

        // The cabinet's slat texture repeats every 5.05 cm on the door panel.
        private const float CabinetDoorDepth = .5638f;
        private const float CabinetSlatSpacing = .05045f;
        private const float CabinetGapCenter = 1.5533f;

        private readonly NetworkVariable<NetworkObjectReference> _hideout = new();
        private readonly NetworkVariable<double> _startedAt = new(-1d);
        private readonly NetworkVariable<double> _barrelPassAt = new(-1d);
        private readonly NetworkVariable<Vector3> _viewerInHideout = new();
        private readonly NetworkVariable<ulong> _viewerClientId = new(ulong.MaxValue);
        private readonly NetworkVariable<NetworkObjectReference> _eyeContactTarget = new();
        private readonly NetworkVariable<double> _eyeContactAt = new(-1d);

        [SerializeField]
        private AudioClip _grinClip;

        private Transform _head;
        private Transform _spine;
        private SkinnedMeshRenderer _face;
        private int _blink;
        private int _leftGrin;
        private int _rightGrin;
        private int _eyeContactGrin;

        private Vector3 _restHeadPosition;
        private Quaternion _restHeadRotation;
        private Quaternion _restSpineRotation;
        private Vector3 _restSpinePosition;
        private bool _posed;
        private Light _faceLight;
        private AudioSource _grinAudio;
        private AudioVolumeBinding _grinVolume;
        private MonsterSounds _sounds;
        private bool _grinSoundArmed;
        private bool _breathMuted;
        private float _eyesOpenedAt = -1f;
        private double _arrivalStepAt = -1d;
        private float _lastBarrelPassWeight;
        private double _eyeContactSoundAt = -1d;

        public static bool Supports(Transform hideout) =>
            hideout.TryGetComponent<HidingCabinet>(out _)
            || hideout.TryGetComponent<HidingBarrel>(out _);

        private void Awake()
        {
            var animator = GetComponent<Animator>();
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            _spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            _face = GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = _face.sharedMesh;
            _blink = mesh.GetBlendShapeIndex(BlinkShape);
            _leftGrin = mesh.GetBlendShapeIndex(LeftGrinShape);
            _rightGrin = mesh.GetBlendShapeIndex(RightGrinShape);
            _eyeContactGrin = mesh.GetBlendShapeIndex(EyeContactGrinShape);
            _sounds = GetComponent<MonsterSounds>();
            if (_grinClip != null)
            {
                var mouth = new GameObject("BigEyes grin audio");
                mouth.transform.SetParent(_head, false);
                mouth.transform.localPosition = _mouthCenter;
                _grinAudio = mouth.AddComponent<AudioSource>();
                _grinAudio.playOnAwake = false;
                _grinAudio.clip = _grinClip;
                _grinAudio.volume = 1f;
                _grinAudio.spatialBlend = 1f;
                _grinAudio.spatialize = true;
                _grinAudio.dopplerLevel = 0f;
                _grinAudio.rolloffMode = AudioRolloffMode.Linear;
                _grinAudio.minDistance = .90f;
                _grinAudio.maxDistance = 2.35f;
                _grinVolume = mouth.AddComponent<AudioVolumeBinding>();
            }
        }

        internal void BeginBarrelPass(Transform hideout)
        {
            if (IsSpawned && IsServer)
            {
                _hideout.Value = new NetworkObjectReference(hideout.GetComponent<NetworkObject>());
                _barrelPassAt.Value = NetworkManager.ServerTime.Time;
            }
        }

        public void Show(Transform hideout, MonsterTarget target, float secondsLeft)
        {
            if (IsSpawned && IsServer && _startedAt.Value < 0d)
            {
                _hideout.Value = new NetworkObjectReference(hideout.GetComponent<NetworkObject>());
                Vector3 eye = target.Position + Vector3.up * (target.IsCrouching ? 1f : 1.53f);
                if (
                    target.TryGetComponent(out FirstPersonPlayerController player)
                    && player.PlayerCamera != null
                )
                {
                    eye = player.PlayerCamera.transform.position;
                }

                _viewerInHideout.Value = hideout.InverseTransformPoint(eye);
                _viewerClientId.Value = target.TryGetComponent(out NetworkObject viewer)
                    ? viewer.OwnerClientId
                    : ulong.MaxValue;
                _startedAt.Value = NetworkManager.ServerTime.Time - (Duration - secondsLeft);
                _barrelPassAt.Value = -1d;
            }
        }

        public void Hide()
        {
            if (IsSpawned && IsServer)
            {
                _startedAt.Value = -1d;
                _barrelPassAt.Value = -1d;
            }
        }

        internal void ShowEyeContact(MonsterTarget target)
        {
            if (IsSpawned && IsServer && target.TryGetComponent(out NetworkObject viewer))
            {
                _eyeContactTarget.Value = new NetworkObjectReference(viewer);
                _eyeContactAt.Value = NetworkManager.ServerTime.Time;
            }
        }

        internal void HideEyeContact()
        {
            if (IsSpawned && IsServer)
            {
                _eyeContactAt.Value = -1d;
            }
        }

        public override void OnNetworkDespawn()
        {
            RestorePose();
            StopGrinAudio();
        }

        private void OnDisable()
        {
            RestorePose();
            StopGrinAudio();
            if (_faceLight != null)
            {
                _faceLight.enabled = false;
            }
        }

        // Restore last frame's offsets before the Animator samples its next pose.
        private void Update()
        {
            RestorePose();
        }

        private void LateUpdate()
        {
            if (
                !IsSpawned
                || _head == null
                || _spine == null
                || (_startedAt.Value < 0d && _barrelPassAt.Value < 0d)
                || !_hideout.Value.TryGet(out var hideout, NetworkManager)
            )
            {
                _grinSoundArmed = false;
                _lastBarrelPassWeight = 0f;
                _eyesOpenedAt = -1f;
                SetBreathMuted(false);
                if (_faceLight != null)
                {
                    _faceLight.enabled = false;
                }

                PoseEyeContact();

                return;
            }

            if (_startedAt.Value < 0d)
            {
                PoseBarrelPass(hideout.GetComponent<HidingBarrel>());
                return;
            }

            float elapsed = (float)(NetworkManager.ServerTime.Time - _startedAt.Value);
            if (_arrivalStepAt != _startedAt.Value)
            {
                _arrivalStepAt = _startedAt.Value;
                if (elapsed < .35f)
                {
                    _sounds?.PlayHideoutArrivalStep();
                }
            }

            float time = elapsed - PeekStart;
            float lean =
                Ease(elapsed, WaitBeforeLean, PeekStart)
                * (1f - Ease(elapsed, PeekStart + 4.82f, Duration));
            float grinTime = GrinTime(time);
            float tilt = Ease(grinTime, GrinStart, 4.06f);
            float blink = Mathf.Max(Blink(time, .62f), Blink(time, SecondBlinkStart));
            float leftGrin = Ease(grinTime, GrinStart, 4.02f);
            float rightGrin = Ease(grinTime, 3.36f, 4.16f);
            Transform opening = hideout.transform;
            Vector3 viewer = _viewerInHideout.Value;
            float side = viewer.x < 0f ? -1f : 1f;
            Vector3 localFace = new Vector3(.22f * side, viewer.y + .05f, .82f);
            Vector3 localLook = viewer;
            if (hideout.TryGetComponent(out HidingBarrel barrel))
            {
                localFace = barrel.PeekFace;
                localLook = barrel.PeekLook;
                localFace.y -= .009f + .004f * tilt;
            }

            SaveRestPose();

            Vector3 right = Vector3.Cross(Vector3.up, -opening.forward);
            _spine.rotation =
                Quaternion.AngleAxis((barrel != null ? -11f : 15f) * lean, right) * _spine.rotation;

            Quaternion localAim =
                Quaternion.LookRotation(localLook - localFace, Vector3.up)
                * Quaternion.AngleAxis(
                    (barrel != null ? -6.5f : -7f) * tilt * side,
                    Vector3.forward
                );
            if (barrel == null)
            {
                localFace.y += AlignEyesWithCabinetGap(localFace, localAim, viewer);
            }

            Vector3 face = opening.TransformPoint(localFace);
            Quaternion aim = opening.rotation * localAim;
            _head.rotation = Quaternion.Slerp(_head.rotation, aim, lean);
            Vector3 faceShift = (face - _head.TransformPoint(_faceCenter)) * lean;
            if (barrel != null)
            {
                // A little of the forehead sits below the lid before the eyes rise into view.
                Vector3 passingFace = BarrelPassFace(barrel);
                Vector3 forehead = opening.TransformPoint(localFace + new Vector3(0f, -.21f, .20f));
                forehead = Vector3.Lerp(passingFace, forehead, Ease(elapsed, 0f, .29f));
                float standing = Ease(elapsed, 0f, .18f) * (1f - lean);
                if (_lastBarrelPassWeight > 0f)
                {
                    standing =
                        Mathf.Lerp(_lastBarrelPassWeight, 1f, Ease(elapsed, 0f, .18f))
                        * (1f - lean);
                }
                faceShift += (forehead - _head.TransformPoint(_faceCenter)) * standing;
            }
            _spine.position += faceShift * .42f;
            _head.position += faceShift * .58f;

            SetWeight(_blink, blink * lean);
            SetWeight(_leftGrin, leftGrin * lean);
            SetWeight(_rightGrin, rightGrin * lean);
            PlayGrinAudio(leftGrin * lean);
            SetBreathMuted(
                time >= EyesOpenAt
                    && (grinTime <= GrinStart || (_grinAudio != null && _grinAudio.isPlaying))
            );
            LightFace(opening, face, lean, barrel != null);
        }

        private void PoseEyeContact()
        {
            if (
                !IsSpawned
                || _eyeContactAt.Value < 0d
                || _head == null
                || _spine == null
                || !_eyeContactTarget.Value.TryGet(out var viewer, NetworkManager)
            )
            {
                return;
            }

            float time = (float)(NetworkManager.ServerTime.Time - _eyeContactAt.Value);
            if (time >= EyeContactDuration)
            {
                return;
            }

            float weight = 1f - Ease(time, EyeContactFadeStart, EyeContactDuration);
            float tilt = Ease(time, 0f, .23f) * weight;
            float grin = Ease(time, .10f, .39f) * weight;
            Vector3 eye = viewer.transform.position + Vector3.up * 1.55f;
            if (viewer.TryGetComponent(out MonsterTarget target) && target.IsCrouching)
            {
                eye.y -= .48f;
            }

            Vector3 look = eye - _head.position;
            if (look.sqrMagnitude < .01f)
            {
                return;
            }

            SaveRestPose();
            Quaternion aim =
                Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(0f, 0f, -17f);
            _head.rotation = Quaternion.Slerp(_head.rotation, aim, tilt);
            if (_eyeContactGrin >= 0)
            {
                SetWeight(_eyeContactGrin, grin);
            }
            else
            {
                SetWeight(_leftGrin, grin);
                SetWeight(_rightGrin, .86f * grin);
            }
            if (grin > 0f && _eyeContactSoundAt != _eyeContactAt.Value && _grinAudio != null)
            {
                _eyeContactSoundAt = _eyeContactAt.Value;
                _grinAudio.spatialBlend = .8f;
                _grinAudio.spatialize = false;
                _grinVolume.ExternalMultiplier = .65f;
                _grinAudio.Play();
            }
        }

        private void PoseBarrelPass(HidingBarrel barrel)
        {
            if (barrel == null)
            {
                return;
            }

            SaveRestPose();
            float elapsed = (float)(NetworkManager.ServerTime.Time - _barrelPassAt.Value);
            _lastBarrelPassWeight = Ease(elapsed, 0f, .26f);
            Vector3 face = BarrelPassFace(barrel);
            Vector3 shift = (face - _head.TransformPoint(_faceCenter)) * _lastBarrelPassWeight;
            _spine.position += shift * .40f;
            _head.position += shift * .60f;
            LightFace(barrel.transform, face, .42f * _lastBarrelPassWeight, true);
        }

        private Vector3 BarrelPassFace(HidingBarrel barrel)
        {
            // Follow the walking root and preserve its facing, including when it turns at the end of the pass.
            Transform opening = barrel.transform;
            Vector3 face = _head.TransformPoint(_faceCenter);
            Vector3 root = opening.InverseTransformPoint(transform.position);
            Vector3 localFace = opening.InverseTransformPoint(face);
            localFace.y =
                barrel.PeekFace.y
                - .05f
                + Mathf.Clamp(face.y - transform.position.y - 1.75f, -.05f, .05f);
            localFace.z = Mathf.Max(localFace.z, root.z - .10f);
            return opening.TransformPoint(localFace);
        }

        private void SaveRestPose()
        {
            _restSpineRotation = _spine.localRotation;
            _restSpinePosition = _spine.localPosition;
            _restHeadPosition = _head.localPosition;
            _restHeadRotation = _head.localRotation;
            _posed = true;
        }

        private float GrinTime(float time)
        {
            if (time < EyesOpenAt)
            {
                _grinSoundArmed = true;
                _eyesOpenedAt = -1f;
            }
            else if (_grinSoundArmed && _eyesOpenedAt < 0f)
            {
                _eyesOpenedAt = Time.unscaledTime;
            }

            // Keep the pause audible even if the network clock steps between animation frames.
            return _eyesOpenedAt < 0f
                ? time
                : Mathf.Min(time, EyesOpenAt + (Time.unscaledTime - _eyesOpenedAt));
        }

        private void PlayGrinAudio(float leftGrin)
        {
            if (_grinSoundArmed && leftGrin > 0f)
            {
                _grinSoundArmed = false;
                if (_grinAudio != null)
                {
                    // The player looking through the gap hears a close cue. Others hear it in world space.
                    bool closeListener = NetworkManager.LocalClientId == _viewerClientId.Value;
                    _grinAudio.spatialBlend = closeListener ? 0f : 1f;
                    _grinAudio.spatialize = !closeListener;
                    _grinVolume.ExternalMultiplier = closeListener ? 1f : .40f;
                    _grinAudio.Play();
                }
            }
        }

        private void StopGrinAudio()
        {
            _grinSoundArmed = false;
            _eyesOpenedAt = -1f;
            _grinAudio?.Stop();
            SetBreathMuted(false);
        }

        private void SetBreathMuted(bool muted)
        {
            if (_breathMuted != muted)
            {
                _breathMuted = muted;
                _sounds?.SetBreathMuted(muted);
            }
        }

        private static float AlignEyesWithCabinetGap(Vector3 face, Quaternion aim, Vector3 viewer)
        {
            Vector3 eyes = face + aim * (_eyeCenter - _faceCenter);
            float atDoor = Mathf.Clamp(
                (CabinetDoorDepth - viewer.z) / Mathf.Max(.01f, eyes.z - viewer.z),
                .25f,
                1f
            );
            float eyeHeight = Mathf.Lerp(viewer.y, eyes.y, atDoor);
            float row = Mathf.Round((eyeHeight - CabinetGapCenter) / CabinetSlatSpacing);
            float gap = CabinetGapCenter + row * CabinetSlatSpacing;
            return (gap - eyeHeight) / atDoor;
        }

        private void LightFace(Transform opening, Vector3 face, float lean, bool barrel)
        {
            if (_faceLight == null)
            {
                var lamp = new GameObject("BigEyes peek face light");
                lamp.transform.SetParent(transform, false);
                _faceLight = lamp.AddComponent<Light>();
                _faceLight.type = LightType.Point;
                _faceLight.range = 1.2f;
                _faceLight.color = new Color(.83f, .88f, 1f);
                _faceLight.shadows = LightShadows.None;
            }

            _faceLight.transform.position = face - opening.forward * .38f + Vector3.up * .06f;
            _faceLight.intensity = (barrel ? .15f : .17f) * lean;
            _faceLight.enabled = lean > .01f;
        }

        private void RestorePose()
        {
            if (!_posed)
            {
                return;
            }

            _head.localPosition = _restHeadPosition;
            _head.localRotation = _restHeadRotation;
            _spine.localRotation = _restSpineRotation;
            _spine.localPosition = _restSpinePosition;
            SetWeight(_blink, 0f);
            SetWeight(_leftGrin, 0f);
            SetWeight(_rightGrin, 0f);
            SetWeight(_eyeContactGrin, 0f);
            _posed = false;
        }

        private void SetWeight(int index, float amount)
        {
            if (index >= 0)
            {
                _face.SetBlendShapeWeight(index, amount * 100f);
            }
        }

        private static float Blink(float time, float start) =>
            Ease(time, start, start + .36f)
            * (1f - Ease(time, start + .48f, start + BlinkDuration));

        private static float Ease(float time, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, (time - start) / (end - start));
    }
}
