using System;
using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Monster;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace FactoryEscape.Player
{
    // 이 피어 화면에만 그리는 사망 점프스케어. 괴물 모델은 여기서만 만드는 복제본이라 다른 플레이어에게 보이지 않는다.
    // 배경 카메라와 괴물 전용 Overlay 카메라가 RenderTexture에 그리고, 맨 위 Canvas가 그 화면으로 HUD·관전 UI까지 덮는다.
    // 괴물은 따로 그리므로 벽에 가려지지 않고, 기존 카메라·AudioListener·UI 코드는 건드리지 않는다.
    //
    // 실제 게임(killer 있음)에서는 마지막으로 보던 화면과 죽인 괴물의 그 순간 상태에서 그대로 이어진다.
    // 첫 프레임은 살아 있을 때의 카메라 위치·방향·화각과 실제 괴물의 위치·방향·크기·Animator 상태·뼈 자세가 같다.
    // 그다음 시점이 괴물 쪽으로 짧게 돌아가고(측면·후면), 괴물은 공격 모션을 느리게 이어 가며 프로필대로 덮친다.
    public sealed class DeathJumpscarePresenter : MonoBehaviour
    {
        // 이름 없는 레이어. 재생 중인 복제본만 쓴다.
        public const int ModelLayer = 31;

        // 목을 늘이는 괴물이 이보다 멀리서(일반 공격의 타격 거리 밖, 목 뻗기 공격) 죽였거나 이보다 바짝 붙어 죽였으면
        // 몸을 PulledNeckDistance 자리에 세운다.
        private const float MaxNeckDistance = 1.8f;
        private const float MinNeckDistance = 0.9f;
        private const float PulledNeckDistance = 1f;

        // 목을 늘이는 괴물이 카메라에서 이 각도 넘게 돌아서 있으면 얼굴이 옆모습으로 나온다.
        private const float MaxNeckSideAngle = 30f;

        private const float FaceNearClip = 0.02f;

        private const float BlackInSeconds = 0.12f;
        private const float BlackHoldSeconds = 0.08f;
        private const float BlackOutSeconds = 0.35f;

        // 괴물 쪽으로 시점이 돌아가는 시간. 정면이면 MinTurnSeconds, 바로 뒤면 MaxTurnSeconds.
        private const float MinTurnSeconds = 0.18f;
        private const float MaxTurnSeconds = 0.6f;

        // 맞은 순간 시점이 짧게 젖혀지는 각도. 맞은 반대쪽으로 기운다.
        private const float ImpactPitchDegrees = 3f;
        private const float ImpactRollDegrees = 4f;

        // 맞은 순간부터 화면 가장자리(Vignette)와 전체(Dim)가 이만큼 어두워진다.
        private const float ImpactVignette = 0.6f;
        private const float ImpactDim = 0.15f;
        private const float ImpactDarkenSeconds = 0.35f;

        // 복제본 뼈를 실제 괴물의 그 순간 자세에서 연출 자세로 넘기는 시간.
        private const float PoseBlendSeconds = 0.2f;

        // 공격 모션이 원래 속도에서 프로필의 느린 속도로 줄어드는 시간 상수.
        private const float PoseSlowSeconds = 0.2f;

        // 반복하지 않는 상태(공격)는 끝나기 전에 멈춰 다음 상태(이동)로 넘어가지 않게 한다.
        private const float MaxClipNormalizedTime = 0.9f;

        // 머리가 공격 자세 방향에서 카메라를 노려보는 방향으로 넘어가는 시간.
        private const float HeadAimRampSeconds = 0.3f;

        // 최종 급습 때 괴물별 머리 꺾임(피치·요)을 줄이는 비율. 0.75면 끝에서 원래의 1/4만 남는다.
        private const float FinalTwistReduction = 0.75f;

        // 카메라 흔들림이 0에서 커지는 시간. 첫 프레임에 화면이 튀지 않게 한다.
        private const float ShakeRampSeconds = 0.1f;

        private MonsterJumpscareProfile _profile;
        private Vector3 _eye;

        // 미리보기(killer 없음)에서 머리가 출발하는 카메라 기준 위치.
        private Vector3 _startOffset;

        private Transform _killer;
        private Transform _barrelGrabHead;
        private bool _fromKiller;
        private Vector3 _killerRootPosition;
        private Quaternion _killerRotation;

        // 실제 괴물과 이름이 같은 복제본 뼈. 처음 PoseBlendSeconds 동안 실제 괴물의 그 순간 자세에서 연출 자세로 넘어간다.
        private Transform[] _blendBones = Array.Empty<Transform>();
        private Quaternion[] _blendFromRotation = Array.Empty<Quaternion>();
        private Vector3[] _blendFromPosition = Array.Empty<Vector3>();
        private Quaternion[] _blendRestRotation = Array.Empty<Quaternion>();
        private Vector3[] _blendRestPosition = Array.Empty<Vector3>();

        // 살아 있을 때 마지막 시점(_startLook)에서 괴물 쪽 시점(_view)으로 _turnSeconds 동안 돌아간다.
        private Quaternion _startLook;
        private Quaternion _view;
        private float _turnSeconds;
        private float _lead;
        private float _impactSide;

        // 이번 프레임 카메라 위치. 괴물이 달려오는 연출에서는 _eye와 같고, 끌려가는 연출에서는 괴물 쪽으로 움직인다.
        private Vector3 _viewer;
        private IJumpscareMotion[] _extraMotions = Array.Empty<IJumpscareMotion>();
        private IJumpscareShot _shot;
        private BigEyesExecution _execution;
        private Vector3 _outsideEye;
        private Renderer[] _victimRenderers = Array.Empty<Renderer>();
        private bool[] _victimWasOff = Array.Empty<bool>();
        private bool _victimHidden;
        private bool _shotFramed;
        private AudioVolumeBinding _screamVolume;
        private float _startedAt;
        private float _seed;
        private Camera _worldCamera;
        private Camera _faceCamera;
        private float _baseFieldOfView;
        private RenderTexture _texture;
        private RawImage _screen;
        private RawImage _vignette;
        private Texture2D _vignetteTexture;
        private Image _black;
        private Light _light;
        private Transform _model;
        private Transform _head;
        private JumpscareNeckReach _neck;
        private Transform[] _straightenBones = Array.Empty<Transform>();
        private Quaternion[] _straightenRotations = Array.Empty<Quaternion>();
        private Vector3 _headRestPosition;
        private Quaternion _headRestRotation;
        private Animator _animator;
        private int _poseState;
        private float _poseStart;
        private float _poseLength = 1f;
        private bool _poseLoops = true;
        private float _initialPoseSpeed;

        // 얼굴 정면 방향과 얼굴 기준점(머리 뼈 기준). 프로필에 메시에서 구운 값이 있으면 그 값을 쓴다.
        private Vector3 _headForwardLocal;
        private Vector3 _faceAnchorLocal;
        private Vector3 _viewOffset;
        private Transform[][] _motionBones = Array.Empty<Transform[]>();
        private Transform[] _restBones = Array.Empty<Transform>();
        private Quaternion[] _restRotations = Array.Empty<Quaternion>();
        private readonly List<Material> _materials = new();

        // 이 피어에 있는 실제 괴물(NetworkObject)의 렌더러. 점프스케어 배경 카메라가 그릴 때만 잠깐 끈다.
        private Renderer[] _realMonsterRenderers = Array.Empty<Renderer>();
        private bool[] _realMonsterWasOff = Array.Empty<bool>();
        private bool _realMonstersHidden;

        public bool IsPlaying { get; private set; }

        public event Action Finished;

        // reference는 화각·후처리 설정을 복사할 원래 카메라다. 꺼져 있어도 된다. eye·look은 마지막으로 보던 화면이다.
        // killer는 이 피어에 있는 실제로 죽인 괴물이다. 주면 그 괴물의 그 순간 자리·자세에서 이어지고, 그동안 이 화면에서만
        // 실제 괴물을 가린다. 없으면(미리보기) 프로필의 시작점·자세로 바로 정면에서 시작한다.
        public static DeathJumpscarePresenter Play(
            MonsterJumpscareProfile profile,
            Camera reference,
            Vector3 eye,
            Quaternion look,
            Transform killer = null,
            float elapsed = 0f
        ) => Play(profile, reference, eye, look, killer, elapsed, default);

        internal static DeathJumpscarePresenter Play(
            MonsterJumpscareProfile profile,
            Camera reference,
            Vector3 eye,
            Quaternion look,
            Transform killer,
            float elapsed,
            BigEyesExecution execution
        )
        {
            var presenter = new GameObject(
                "DeathJumpscare"
            ).AddComponent<DeathJumpscarePresenter>();
            presenter.Begin(profile, reference, eye, look, killer, elapsed, execution);
            return presenter;
        }

        private void Begin(
            MonsterJumpscareProfile profile,
            Camera reference,
            Vector3 eye,
            Quaternion look,
            Transform killer,
            float elapsed,
            BigEyesExecution execution
        )
        {
            _profile = profile;
            _execution = execution;
            _killer = killer;
            _fromKiller = killer != null;
            _startOffset = profile.StartOffset;
            _eye = eye;
            _viewer = eye;
            _startLook = look;
            _view = look;
            _startedAt = Time.unscaledTime - elapsed;
            _seed = UnityEngine.Random.value * 100f;
            IsPlaying = true;

            _texture = new RenderTexture(
                Mathf.Max(1, Screen.width),
                Mathf.Max(1, Screen.height),
                24
            );
            _worldCamera = CreateCamera("JumpscareWorldCamera", transform, reference);
            _worldCamera.cullingMask =
                (reference != null ? reference.cullingMask : ~0) & ~(1 << ModelLayer);
            _worldCamera.targetTexture = _texture;
            var worldData = _worldCamera.GetUniversalAdditionalCameraData();
            CopyRenderSettings(reference, worldData);
            worldData.renderType = CameraRenderType.Base;

            _faceCamera = CreateCamera("JumpscareFaceCamera", _worldCamera.transform, reference);
            _faceCamera.cullingMask = 1 << ModelLayer;
            // 얼굴이 렌즈 바로 앞까지 오므로 가까운 면을 자르지 않는다. 배경 카메라는 원래 카메라 값 그대로다.
            _faceCamera.nearClipPlane = FaceNearClip;
            var faceData = _faceCamera.GetUniversalAdditionalCameraData();
            CopyRenderSettings(reference, faceData);
            faceData.renderType = CameraRenderType.Overlay;
            faceData.renderShadows = false;
            worldData.cameraStack.Add(_faceCamera);
            _baseFieldOfView = _worldCamera.fieldOfView;

            CreateScreen();
            HideRealMonstersFromView();
            CreateModel();
            AimViewAtKiller();
            if (_shot != null)
            {
                _lead = 0f;
                if (_execution.FromHideout)
                {
                    _lead = _execution.FromBarrel ? BigEyesExecution.BarrelPullEnd : .24f;
                    _outsideEye = _execution.FromBarrel
                        ? _execution.BitePosition + Vector3.up * 1.48f
                        : _eye;
                    var killerAnimator = _killer != null ? _killer.GetComponent<Animator>() : null;
                    if (_execution.FromBarrel && killerAnimator != null && killerAnimator.isHuman)
                    {
                        _barrelGrabHead = killerAnimator.GetBoneTransform(HumanBodyBones.Head);
                    }
                    var victim =
                        reference != null ? reference.GetComponentInParent<PlayerHealth>() : null;
                    if (victim != null)
                    {
                        _victimRenderers = victim.GetComponentsInChildren<Renderer>(true);
                        _victimWasOff = new bool[_victimRenderers.Length];
                    }
                }
                else
                {
                    FrameShot(_eye, _view);
                }
            }

            CreateLight();
            PlayScream();
            LateUpdate();
        }

        private void FrameShot(Vector3 eye, Quaternion view, Transform previousHead = null)
        {
            _shot.Frame(_worldCamera, eye, view, previousHead);
            _faceCamera.fieldOfView = _worldCamera.fieldOfView;
            _shotFramed = true;
            if (_light != null)
            {
                PositionShotLight();
            }
        }

        private void PullCameraOutOfBarrel(float time)
        {
            _execution.BarrelPull(time, out float lift, out float cross, out float lower);
            Vector3 position = Vector3.Lerp(_eye, _execution.BarrelRim, cross);
            position.y = Mathf.Lerp(_eye.y, _execution.BarrelRim.y + .43f, lift);
            position = Vector3.Lerp(position, _outsideEye, lower);
            Quaternion view = Quaternion.LookRotation(-_execution.Facing, Vector3.up);
            if (_barrelGrabHead != null)
            {
                Vector3 look = _barrelGrabHead.position + Vector3.up * .12f - position;
                if (look.sqrMagnitude > .01f)
                {
                    view = Quaternion.Slerp(Quaternion.LookRotation(look, Vector3.up), view, lower);
                }
            }

            float turn = BigEyesExecution.Ease(
                time,
                BigEyesExecution.GrabStart,
                BigEyesExecution.BarrelLiftStart
            );
            Quaternion rotation = Quaternion.Slerp(_startLook, view, turn);
            rotation *= Quaternion.Euler(
                13f * lift * (1f - lower),
                0f,
                -6f * Mathf.Sin(cross * Mathf.PI)
            );
            _worldCamera.transform.SetPositionAndRotation(position, rotation);
            _light.cullingMask = _worldCamera.cullingMask;
            _light.intensity = _profile.LightIntensity * Mathf.Lerp(.32f, .62f, lift);
            PositionShotLight();
        }

        private void PositionShotLight()
        {
            _light.transform.position = _worldCamera.transform.TransformPoint(
                new Vector3(0f, .45f, -.25f)
            );
        }

        private static Camera CreateCamera(string name, Transform parent, Camera reference)
        {
            var cameraObject = new GameObject(name);
            cameraObject.transform.SetParent(parent, false);
            var camera = cameraObject.AddComponent<Camera>();
            if (reference != null)
            {
                camera.CopyFrom(reference);
            }
            else
            {
                camera.nearClipPlane = FaceNearClip;
            }

            camera.targetTexture = null;
            camera.enabled = true;
            return camera;
        }

        // Camera.CopyFrom은 URP 설정을 복사하지 않는다. 후처리·안티앨리어싱·볼륨이 빠지면 첫 프레임부터 밝기·색감이 달라진다.
        private static void CopyRenderSettings(
            Camera reference,
            UniversalAdditionalCameraData target
        )
        {
            if (
                reference == null
                || !reference.TryGetComponent(out UniversalAdditionalCameraData source)
            )
            {
                return;
            }

            target.renderPostProcessing = source.renderPostProcessing;
            target.antialiasing = source.antialiasing;
            target.antialiasingQuality = source.antialiasingQuality;
            target.volumeLayerMask = source.volumeLayerMask;
            target.volumeTrigger = source.volumeTrigger;
            target.stopNaN = source.stopNaN;
            target.dithering = source.dithering;
            target.renderShadows = source.renderShadows;
        }

        private void CreateScreen()
        {
            var canvasObject = new GameObject("JumpscareScreen");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            _screen = CreateFullScreen<RawImage>("View", canvas.transform);
            _screen.texture = _texture;
            _vignetteTexture = CreateVignetteTexture();
            _vignette = CreateFullScreen<RawImage>("Vignette", canvas.transform);
            _vignette.texture = _vignetteTexture;
            _vignette.color = Color.clear;
            _black = CreateFullScreen<Image>("Black", canvas.transform);
            _black.color = Color.clear;
        }

        // 가운데는 투명하고 가장자리로 갈수록 검은 원형 그라데이션. 맞은 충격에 시야가 좁아지는 느낌을 준다.
        private static Texture2D CreateVignetteTexture()
        {
            const int Size = 64;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "JumpscareVignette",
            };
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = ((x + 0.5f) / Size * 2f) - 1f;
                    float v = ((y + 0.5f) / Size * 2f) - 1f;
                    float edge = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.InverseLerp(0.45f, 1.35f, Mathf.Sqrt((u * u) + (v * v)))
                    );
                    pixels[(y * Size) + x] = new Color32(255, 255, 255, (byte)(edge * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static T CreateFullScreen<T>(string name, Transform parent)
            where T : Graphic
        {
            var graphicObject = new GameObject(name, typeof(RectTransform));
            graphicObject.transform.SetParent(parent, false);
            var rect = (RectTransform)graphicObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var graphic = graphicObject.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        private void CreateModel()
        {
            bool copyKiller = _fromKiller && _profile.ModelFromKiller;
            var source = copyKiller ? _killer.gameObject : _profile.Model;
            if (source == null)
            {
                return;
            }

            // 목을 뻗은 채 죽였으면(LongNeck) 머리를 떼어 낸 모습이 복사되지 않게 먼저 원래 모습으로 되돌린다.
            if (copyKiller && _killer.TryGetComponent(out MonsterNeckLunge lunge))
            {
                lunge.Cancel();
            }

            // 비활성 부모 아래에서 만들어 Awake 전에 AI·네트워크·충돌·소리 부품을 떼어 낸다.
            // 그래서 실제 괴물 인스턴스나 프리팹을 그대로 써도 화면용 외형만 남는다.
            var holder = new GameObject("JumpscareModelHolder");
            holder.SetActive(false);
            var model = Instantiate(source, holder.transform);
            StripToVisual(model);
            model.transform.SetParent(transform, false);
            Destroy(holder);
            _model = model.transform;
            _extraMotions = model.GetComponentsInChildren<IJumpscareMotion>(true);
            _shot = model.GetComponentInChildren<IJumpscareShot>(true);
            if (_fromKiller)
            {
                // 죽인 괴물과 같은 자리·방향·크기에서 시작한다. 전용 모델도 같은 뼈대라 같은 크기로 맞춘다.
                _killerRootPosition = PlantedPosition(_killer.position);
                _killerRotation = PlantedRotation(_killerRootPosition, _killer.rotation);
                _model.SetPositionAndRotation(_killerRootPosition, _killerRotation);
                _model.localScale = _killer.lossyScale;
            }
            else
            {
                _model.localScale *= _profile.ModelScale;
            }

            foreach (var child in model.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = ModelLayer;
            }

            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                renderer.forceRenderingOff = false;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    skinned.updateWhenOffscreen = true;
                }

                // 실제 괴물을 복사했으면 머티리얼도 그대로 둔다. 바꾸면 첫 프레임에 색이 달라진다.
                if (!copyKiller && _profile.Albedo != null)
                {
                    foreach (var material in renderer.materials)
                    {
                        _materials.Add(material);
                        material.SetTexture("_BaseMap", _profile.Albedo);
                        material.SetTexture("_MainTex", _profile.Albedo);
                        material.SetColor("_BaseColor", Color.white);
                    }
                }
            }

            var animator = model.GetComponentInChildren<Animator>();
            _head = FindHead(_model, animator);
            if (_profile.NeckWeights != null && _head != _model)
            {
                _neck = JumpscareNeckReach.Create(
                    _model,
                    _head,
                    _profile.NeckWeights,
                    _profile.NeckBones
                );
            }

            _motionBones = ResolveMotionBones();
            CacheStraightenPose();
            CacheRestPose();
            _headForwardLocal = _profile.HasFaceAnchor
                ? _profile.FaceNormal.normalized
                : HeadForwardAtRest();
            _faceAnchorLocal = _profile.HasFaceAnchor ? _profile.FaceAnchor : Vector3.zero;
            if (_head != null)
            {
                _headRestPosition = _head.localPosition;
                _headRestRotation = _head.localRotation;
            }
            if (!_fromKiller)
            {
                var start = _eye + (_view * _startOffset);
                _model.rotation = FacingRotation(start);
            }

            StartPose(animator);
            if (_fromKiller)
            {
                CaptureKillerPose();
            }
        }

        // 머리의 얼굴 방향(머리 뼈 기준 축). 기본 자세(bind pose)에서 얼굴이 보는 모델 기준 방향을 머리 뼈 기준으로 바꾼다.
        // 실제 괴물을 복사하면 이미 공격 자세라 지금 머리 방향으로는 얼굴 방향을 알 수 없다.
        private Vector3 HeadForwardAtRest()
        {
            // 얼굴 방향은 모델마다 검증한 프로필 값이다(JumpscareFaceAxisCheck). 몸 회전(_bodyEuler)과 섞지 않는다.
            var faceInModel = _profile.FaceForward.normalized;
            if (_head == null)
            {
                return faceInModel;
            }

            foreach (var skinned in _model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int index = Array.IndexOf(skinned.bones, _head);
                if (index < 0 || skinned.sharedMesh == null)
                {
                    continue;
                }

                var bindposes = skinned.sharedMesh.bindposes;
                if (index >= bindposes.Length)
                {
                    continue;
                }

                var headInRenderer = bindposes[index].inverse.rotation;
                var rendererInModel =
                    Quaternion.Inverse(_model.rotation) * skinned.transform.rotation;
                var headInModel = rendererInModel * headInRenderer;
                return Quaternion.Inverse(headInModel) * faceInModel;
            }

            return _head.InverseTransformDirection(_model.rotation * faceInModel);
        }

        // 실제 괴물이 재생 중이던 상태와 그 시점, 파라미터를 그대로 이어받는다. 같은 컨트롤러를 쓰므로 자세가 같다.
        // 미리보기는 프로필의 상태·시점에서 시작한다.
        private void StartPose(Animator animator)
        {
            if (animator == null)
            {
                return;
            }

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            var killerAnimator = _fromKiller ? _killer.GetComponentInChildren<Animator>() : null;
            if (killerAnimator != null && killerAnimator.runtimeAnimatorController != null)
            {
                animator.runtimeAnimatorController = killerAnimator.runtimeAnimatorController;
                CopyParameters(killerAnimator, animator);
                var playing = killerAnimator.IsInTransition(0)
                    ? killerAnimator.GetNextAnimatorStateInfo(0)
                    : killerAnimator.GetCurrentAnimatorStateInfo(0);
                _poseState = playing.fullPathHash;
                _poseStart = playing.normalizedTime;
                _poseLength = Mathf.Max(0.01f, playing.length);
                _poseLoops = playing.loop;
                _initialPoseSpeed = 1f;
                animator.Play(_poseState, 0, _poseStart);
                animator.Update(0f);
            }
            else
            {
                if (_profile.Controller != null)
                {
                    animator.runtimeAnimatorController = _profile.Controller;
                }

                int state = Animator.StringToHash(_profile.PoseState);
                if (animator.runtimeAnimatorController != null && animator.HasState(0, state))
                {
                    animator.Play(state, 0, _profile.PoseTime);
                    animator.Update(0f);
                    _poseLength = Mathf.Max(0.01f, animator.GetCurrentAnimatorStateInfo(0).length);
                    _poseState = state;
                    _poseStart = _profile.PoseTime;
                }

                _initialPoseSpeed = _profile.PoseSpeed;
            }

            // 자세는 연출 시간으로 직접 정한다. 프레임 수와 상관없이 같은 시점에 같은 자세가 나온다.
            animator.speed = 0f;
            _animator = animator;
        }

        private static void CopyParameters(Animator from, Animator to)
        {
            foreach (var parameter in from.parameters)
            {
                switch (parameter.type)
                {
                    case AnimatorControllerParameterType.Float:
                        to.SetFloat(parameter.nameHash, from.GetFloat(parameter.nameHash));
                        break;
                    case AnimatorControllerParameterType.Int:
                        to.SetInteger(parameter.nameHash, from.GetInteger(parameter.nameHash));
                        break;
                    case AnimatorControllerParameterType.Bool:
                        to.SetBool(parameter.nameHash, from.GetBool(parameter.nameHash));
                        break;
                }
            }
        }

        // 괴물 쪽 최종 시점과 돌아가는 시간을 정한다. 정면이면 거의 돌지 않고, 측면·후면이면 맞은 쪽으로 짧게 돌아간다.
        private void AimViewAtKiller()
        {
            if (!_fromKiller || _head == null)
            {
                return;
            }

            var toHead = _head.position - _eye;
            var flat = new Vector3(toHead.x, 0f, toHead.z);
            if (flat.sqrMagnitude < 1e-4f)
            {
                return;
            }

            // 프로필의 끝점·얼굴 구도는 수평 시점 기준이다. 위아래는 보던 각도에서 수평으로 돌아온다.
            _view = Quaternion.LookRotation(flat, Vector3.up);
            float angle = Quaternion.Angle(_startLook, _view);
            _turnSeconds = Mathf.Lerp(MinTurnSeconds, MaxTurnSeconds, angle / 180f);
            _lead = _turnSeconds * _profile.TurnLead;
            _impactSide = Vector3.Dot(_startLook * Vector3.right, flat) >= 0f ? 1f : -1f;
        }

        // 목을 늘여 얼굴을 가져오는 괴물이 멀리서(목 뻗기 공격) 죽였으면 몸을 일반 공격 거리까지 당겨 세운다.
        // 목을 1 m 넘게 늘이면 헬멧·옷깃이 목을 따라 늘어나 머리가 일그러진다.
        // 반대로 바짝 붙어 죽였으면 카메라가 몸에 파묻히므로 같은 거리까지 물려 세운다.
        private Vector3 PlantedPosition(Vector3 killer)
        {
            var away = killer - _eye;
            away.y = 0f;
            float distance = away.magnitude;
            if (
                _profile.NeckWeights == null
                || (distance >= MinNeckDistance && distance <= MaxNeckDistance)
            )
            {
                return killer;
            }

            // 카메라와 겹쳐 있으면 방향을 알 수 없어 바라보던 쪽 앞에 세운다.
            if (distance < 1e-3f)
            {
                away = _view * Vector3.forward;
                away.y = 0f;
            }

            var near = _eye + (away.normalized * PulledNeckDistance);
            near.y = killer.y;
            return near;
        }

        // 목을 늘이는 괴물(LongNeck)은 얼굴이 가슴 뼈에 묶여 있어 몸이 카메라를 봐야 얼굴이 보인다.
        // 옆이나 등을 보인 채 죽였으면 구도를 잡기 전에 몸을 카메라 쪽으로 돌려 세운다. 정면에서 죽였으면 그대로 둔다.
        private Quaternion PlantedRotation(Vector3 position, Quaternion killer)
        {
            var toEye = _eye - position;
            toEye.y = 0f;
            if (_profile.NeckWeights == null || toEye.sqrMagnitude < 1e-4f)
            {
                return killer;
            }

            var facing = Quaternion.LookRotation(toEye.normalized, Vector3.up);
            return Quaternion.Angle(killer, facing) > MaxNeckSideAngle ? facing : killer;
        }

        private Transform FindHead(Transform root, Animator animator)
        {
            if (!string.IsNullOrEmpty(_profile.HeadBone))
            {
                foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                {
                    if (bone.name == _profile.HeadBone)
                    {
                        return bone;
                    }
                }
            }

            if (animator != null && animator.isHuman)
            {
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                {
                    return head;
                }
            }

            return root;
        }

        // 같은 모델에서 만든 실제 괴물과 복제본은 뼈 이름이 같다. 그 순간 실제 자세를 기록해 첫 프레임에 그대로 입힌다.
        private void CaptureKillerPose()
        {
            var real = new Dictionary<string, Transform>();
            foreach (var bone in _killer.GetComponentsInChildren<Transform>(true))
            {
                if (bone != _killer)
                {
                    real.TryAdd(bone.name, bone);
                }
            }

            var bones = new List<Transform>();
            foreach (var bone in _model.GetComponentsInChildren<Transform>(true))
            {
                if (bone != _model && real.ContainsKey(bone.name))
                {
                    bones.Add(bone);
                }
            }

            _blendBones = bones.ToArray();
            _blendFromRotation = new Quaternion[_blendBones.Length];
            _blendFromPosition = new Vector3[_blendBones.Length];
            _blendRestRotation = new Quaternion[_blendBones.Length];
            _blendRestPosition = new Vector3[_blendBones.Length];
            for (int i = 0; i < _blendBones.Length; i++)
            {
                var source = real[_blendBones[i].name];
                _blendFromRotation[i] = source.localRotation;
                _blendFromPosition[i] = source.localPosition;
                _blendRestRotation[i] = _blendBones[i].localRotation;
                _blendRestPosition[i] = _blendBones[i].localPosition;
            }
        }

        // 애니메이터가 정한 자세를 실제 괴물의 그 순간 자세에서 섞어 시작한다. 0초에는 실제 괴물과 같다.
        private void BlendFromKiller(float time)
        {
            if (!_fromKiller || time >= PoseBlendSeconds)
            {
                return;
            }

            float blend = Mathf.SmoothStep(0f, 1f, time / PoseBlendSeconds);
            for (int i = 0; i < _blendBones.Length; i++)
            {
                var bone = _blendBones[i];
                bone.localRotation = Quaternion.Slerp(
                    _blendFromRotation[i],
                    bone.localRotation,
                    blend
                );
                bone.localPosition = Vector3.Lerp(_blendFromPosition[i], bone.localPosition, blend);
            }
        }

        private static void StripToVisual(GameObject model)
        {
            // RequireComponent로 묶인 부품은 의존하는 쪽부터 지워야 하므로 여러 번 돈다.
            for (int pass = 0; pass < 6; pass++)
            {
                bool removed = false;
                foreach (var component in model.GetComponentsInChildren<Component>(true))
                {
                    if (IsVisual(component) || IsRequiredByOther(component))
                    {
                        continue;
                    }

                    DestroyImmediate(component);
                    removed = true;
                }

                if (!removed)
                {
                    return;
                }
            }
        }

        private static bool IsVisual(Component component)
        {
            return component is Transform
                || component is Animator
                || component is Renderer
                || component is MeshFilter
                || component is IJumpscareMotion
                || component is IJumpscareShot
                || component is JumpscareSmoothNormals;
        }

        private static bool IsRequiredByOther(Component component)
        {
            var type = component.GetType();
            foreach (var other in component.GetComponents<Component>())
            {
                if (other == component)
                {
                    continue;
                }

                foreach (
                    RequireComponent require in other
                        .GetType()
                        .GetCustomAttributes(typeof(RequireComponent), true)
                )
                {
                    if (
                        (require.m_Type0 != null && require.m_Type0.IsAssignableFrom(type))
                        || (require.m_Type1 != null && require.m_Type1.IsAssignableFrom(type))
                        || (require.m_Type2 != null && require.m_Type2.IsAssignableFrom(type))
                    )
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void CreateLight()
        {
            var lightObject = new GameObject("JumpscareLight");
            lightObject.transform.SetParent(_worldCamera.transform, false);
            // 얼굴 바로 앞에 두면 하얗게 타므로 카메라 위쪽 뒤에서 내려 비춘다.
            lightObject.transform.localPosition = new Vector3(0f, 0.45f, -0.25f);
            _light = lightObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.range = 3f;
            _light.color = _profile.LightColor;
            _light.intensity = _fromKiller && _shot == null ? 0f : _profile.LightIntensity;
            if (_shot != null)
            {
                lightObject.transform.SetParent(transform, true);
            }

            _light.shadows = LightShadows.None;
            _light.cullingMask = 1 << ModelLayer;
        }

        private void PlayScream()
        {
            if (_profile.Scream == null)
            {
                return;
            }

            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.pitch = _profile.ScreamPitch;
            source.volume = _profile.ScreamVolume;
            source.ignoreListenerPause = true;
            // 설정의 효과음 볼륨을 따른다. 바인딩이 Awake에서 지금 볼륨을 기준으로 잡는다.
            _screamVolume = gameObject.AddComponent<AudioVolumeBinding>();
            source.PlayOneShot(_profile.Scream);
        }

        private Quaternion FacingRotation(Vector3 from)
        {
            var toEye = _eye - from;
            toEye.y = 0f;
            if (toEye.sqrMagnitude < 1e-4f)
            {
                toEye = _view * Vector3.back;
            }

            return Quaternion.LookRotation(toEye.normalized, Vector3.up)
                * Quaternion.Euler(_profile.BodyEuler);
        }

        private void LateUpdate()
        {
            if (!IsPlaying)
            {
                return;
            }

            // time은 실제로 흐른 시간(공격 모션·시점 회전), act는 괴물별 연출 시간이다. 시점이 돌아가는 동안 act는 늦게 시작한다.
            float time = Time.unscaledTime - _startedAt;
            float act = Mathf.Max(0f, time - _lead);
            float rushStart = _profile.PreRushSeconds;
            float rushEnd = rushStart + _profile.RushSeconds;
            float holdEnd = rushEnd + _profile.HoldSeconds;
            float blackEnd = holdEnd + BlackInSeconds + BlackHoldSeconds;
            if (act >= blackEnd + BlackOutSeconds)
            {
                IsPlaying = false;
                Finished?.Invoke();
                Destroy(gameObject);
                return;
            }

            float impact =
                _shot == null ? Mathf.SmoothStep(0f, 1f, time / ImpactDarkenSeconds) : 0f;
            _vignette.color = new Color(0f, 0f, 0f, ImpactVignette * impact);
            _black.color = new Color(
                0f,
                0f,
                0f,
                Mathf.Max(ImpactDim * impact, BlackAlpha(act, holdEnd, blackEnd))
            );
            bool showView = act < blackEnd;
            bool showLiveHideout = _execution.FromHideout && _shot != null && time < _lead;
            _screen.enabled = showView;
            _worldCamera.enabled = showView;
            if (_model != null)
            {
                _model.gameObject.SetActive(showView && !showLiveHideout);
            }

            if (!showView)
            {
                return;
            }

            if (_shot != null)
            {
                if (showLiveHideout)
                {
                    if (_execution.FromBarrel)
                    {
                        PullCameraOutOfBarrel(time);
                    }
                    else
                    {
                        _worldCamera.transform.SetPositionAndRotation(_eye, _startLook);
                        _light.cullingMask = _worldCamera.cullingMask;
                        _light.intensity = _profile.LightIntensity * .35f;
                        PositionShotLight();
                    }
                    return;
                }

                if (!_shotFramed)
                {
                    Transform previousHead = null;
                    var killerAnimator = _killer != null ? _killer.GetComponent<Animator>() : null;
                    if (killerAnimator != null && killerAnimator.isHuman)
                    {
                        previousHead = killerAnimator.GetBoneTransform(HumanBodyBones.Head);
                        CaptureKillerPose();
                        BlendFromKiller(0f);
                    }

                    FrameShot(
                        _outsideEye,
                        _execution.FromBarrel
                            ? Quaternion.LookRotation(-_execution.Facing, Vector3.up)
                            : _view,
                        previousHead
                    );
                    _light.cullingMask = 1 << ModelLayer;
                    _light.intensity = _profile.LightIntensity;
                }

                if (_screamVolume != null)
                {
                    _screamVolume.ExternalMultiplier = _shot.BackgroundVolume(act);
                }

                float opacity = Mathf.Max(_black.color.a, _shot.Apply(act, _worldCamera));
                _faceCamera.fieldOfView = _worldCamera.fieldOfView;
                _black.color = new Color(0f, 0f, 0f, opacity);
                return;
            }

            float progress = RushProgress(act, rushStart);
            var end = _eye + (_view * EndLocal(act, rushEnd));
            if (_model != null)
            {
                PoseMonster(time, act, progress, end);
            }

            UpdateCamera(time, act, rushStart, rushEnd, progress);
            if (_model != null)
            {
                AimHead(time, act, progress);
                PlaceFace(act, rushEnd, progress);
                BendNeck(act);
                foreach (var motion in _extraMotions)
                {
                    motion.Apply(act, _worldCamera);
                }
            }

            if (_fromKiller)
            {
                _light.intensity = _profile.LightIntensity * progress;
            }
        }

        // 멈춘 뒤 검게 덮고, 잠깐 유지한 다음 걷어 내 아래의 관전 화면을 드러낸다.
        private static float BlackAlpha(float act, float holdEnd, float blackEnd)
        {
            if (act < holdEnd)
            {
                return 0f;
            }

            if (act < holdEnd + BlackInSeconds)
            {
                return (act - holdEnd) / BlackInSeconds;
            }

            if (act < blackEnd)
            {
                return 1f;
            }

            return 1f - (act - blackEnd) / BlackOutSeconds;
        }

        // 0이면 머리가 출발점(실제 괴물 머리), 1이면 카메라 앞 끝점이다.
        private float RushProgress(float act, float rushStart)
        {
            float rush = Mathf.Clamp01((act - rushStart) / _profile.RushSeconds);
            return Mathf.Pow(rush, _profile.RushSharpness);
        }

        // 머리가 닿는 카메라 기준 끝점. 멈춘 동안 조금 더 다가온다.
        private Vector3 EndLocal(float act, float rushEnd)
        {
            if (act < rushEnd)
            {
                return _profile.EndOffset;
            }

            float hold = Mathf.Clamp01((act - rushEnd) / Mathf.Max(0.01f, _profile.HoldSeconds));
            return _profile.EndOffset
                + (Vector3.back * (_profile.HoldLean * Mathf.Sin(hold * Mathf.PI * 0.5f)));
        }

        private void UpdateCamera(
            float time,
            float act,
            float rushStart,
            float rushEnd,
            float progress
        )
        {
            // 덮치는 순간 가장 크게 흔들고 점점 가라앉는다.
            float slam = act < rushEnd ? 0f : Mathf.Exp(-(act - rushEnd) * 6f);
            float shake =
                _profile.ShakeDegrees * (0.35f + slam) * Mathf.Clamp01(time / ShakeRampSeconds);
            float rate = time * 25f;
            var jitter = Quaternion.Euler(
                (Mathf.PerlinNoise(_seed, rate) - 0.5f) * 2f * shake,
                (Mathf.PerlinNoise(_seed + 7f, rate) - 0.5f) * 2f * shake,
                0f
            );

            // 맞은 순간 짧게 젖혀졌다가 돌아온다.
            float hit = time < 0.06f ? time / 0.06f : Mathf.Exp(-(time - 0.06f) * 9f);
            var recoil = Quaternion.Euler(
                -ImpactPitchDegrees * hit,
                0f,
                ImpactRollDegrees * _impactSide * hit
            );

            _viewer = _eye;
            if (_profile.PullViewer && _head != null)
            {
                // 괴물은 제자리에 있고 카메라가 머리 앞 끝점까지 끌려간다. 배경이 움직여 끌려가는 것이 보인다.
                var pulled = _head.position - (_view * EndLocal(act, rushEnd));
                _viewer = Vector3.Lerp(_eye, pulled, progress);
            }

            _viewOffset = Vector3.zero;
            foreach (var motion in _extraMotions)
            {
                _viewOffset += _view * motion.ViewOffset(act);
            }

            _viewer += _viewOffset;

            float turn = _turnSeconds > 0f ? SmootherStep(time / _turnSeconds) : 1f;
            var look = Quaternion.Slerp(_startLook, _view, turn);
            _worldCamera.transform.SetPositionAndRotation(_viewer, look * recoil * jitter);
            float kick = Mathf.Pow(Mathf.Clamp01((act - rushStart) / _profile.RushSeconds), 2f);
            _worldCamera.fieldOfView = _baseFieldOfView + (_profile.FovKick * kick);
            _faceCamera.fieldOfView = _worldCamera.fieldOfView;
        }

        private static float SmootherStep(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * x * ((x * ((x * 6f) - 15f)) + 10f);
        }

        // 몸 위치·방향, 애니메이션 자세, 괴물별 뼈 움직임을 정하고 머리를 끝점 쪽으로 옮긴다.
        private void PoseMonster(float time, float act, float progress, Vector3 end)
        {
            bool planted = _profile.Planted || _profile.PullViewer;
            if (_fromKiller)
            {
                var facing = FacingRotation(_killerRootPosition);
                float turnBody = planted
                    ? 0f
                    : Mathf.SmoothStep(
                        0f,
                        1f,
                        act / Mathf.Max(0.05f, _profile.PreRushSeconds + _profile.RushSeconds)
                    );
                _model.SetPositionAndRotation(
                    _killerRootPosition,
                    Quaternion.Slerp(_killerRotation, facing, turnBody)
                );
            }

            // 애니메이션이 쓰지 않는 뼈가 지난 프레임의 섞인 자세를 끌고 가지 않게 기본 자세에서 다시 계산한다.
            for (int i = 0; i < _blendBones.Length; i++)
            {
                _blendBones[i].localRotation = _blendRestRotation[i];
                _blendBones[i].localPosition = _blendRestPosition[i];
            }

            for (int i = 0; i < _restBones.Length; i++)
            {
                _restBones[i].localRotation = _restRotations[i];
            }

            // 머리는 매 프레임 노려보기·목 늘이기로 옮기므로, 애니메이터가 쓰지 않는 리그에서도 지난 프레임 값이 쌓이지 않게 되돌린다.
            if (_head != null && _head != _model)
            {
                _head.SetLocalPositionAndRotation(_headRestPosition, _headRestRotation);
            }

            if (_animator != null && _poseState != 0)
            {
                _animator.Play(_poseState, 0, PoseTime(time));
                _animator.Update(0f);
            }

            BlendFromKiller(time);
            Straighten(act);
            ApplyBoneMotions(act);

            if (!_fromKiller)
            {
                // 미리보기: 머리가 시작점에서 끝점으로 곧게 온다. 끌려가는 연출은 머리를 시작점에 둔다.
                var start = _eye + (_view * _startOffset);
                var anchor = planted ? start : Vector3.Lerp(start, end, progress);
                _model.rotation = FacingRotation(anchor);
                _model.position += anchor - _head.position;
            }

            if (_neck != null)
            {
                // 몸은 그 자리에 두고 머리만 끝점으로 보낸다. 목은 머리를 노려보게 돌린 뒤(BendNeck) 머리 아래로 이어 붙인다.
                _neck.CaptureRest();
                _head.position = Vector3.Lerp(_head.position, end, progress);
                return;
            }

            if (_fromKiller && !planted)
            {
                // 실제 괴물 머리 자리에서 끝점으로 덮친다. 시작할 때는 이동이 0이라 실제 괴물과 같은 자리다.
                _model.position += (end - _head.position) * progress;
            }
        }

        // 머리 뼈 피벗이 아니라 얼굴 기준점이 카메라 앞 _faceDistance(가운데)에 오게 맞춘다. 덮칠수록(progress) 정확해진다.
        // 머리 뼈와 얼굴 사이 거리가 괴물마다 달라, 피벗 기준이면 얼굴 표면이 렌즈 앞까지 와서 화면을 덮는다.
        // 달려드는 괴물은 몸을, 목을 늘이는 괴물은 머리를, 끌어오는 괴물은 카메라를 옮긴다.
        private void PlaceFace(float act, float rushEnd, float progress)
        {
            if (_head == null || _head == _model || progress <= 0f)
            {
                return;
            }

            float lean = _profile.EndOffset.z - EndLocal(act, rushEnd).z;
            var faceLocal = new Vector3(0f, _profile.EndOffset.y, _profile.FaceDistance - lean);
            var face = _head.TransformPoint(_faceAnchorLocal);
            if (_profile.PullViewer)
            {
                var pulled = face - (_view * faceLocal);
                _viewer = Vector3.Lerp(_eye, pulled, progress) + _viewOffset;
                _worldCamera.transform.position = _viewer;
                return;
            }

            var shift = (_eye + (_view * faceLocal) - face) * progress;
            if (_neck != null)
            {
                _head.position += shift;
            }
            else if (!_profile.Planted || !_fromKiller)
            {
                _model.position += shift;
            }
        }

        // 목은 머리보다 먼저 솟아 굽이치기 시작하고, 다 뻗은 뒤에는 굽이침이 잦아든다.
        private void BendNeck(float act)
        {
            if (_neck == null)
            {
                return;
            }

            float rush = Mathf.Clamp01((act - _profile.PreRushSeconds) / _profile.RushSeconds);
            float settle = Mathf.Clamp01(
                (act - _profile.PreRushSeconds - _profile.RushSeconds)
                    / Mathf.Max(0.01f, _profile.HoldSeconds)
            );
            _neck.Pose(Mathf.SmoothStep(0f, 1f, rush), settle, act, _view * Vector3.right);
        }

        // 실제 괴물은 원래 속도로 재생하다가 프로필의 느린 속도로 줄어든다. 공격 모션이 끝나 이동 자세로 넘어가지 않게 멈춘다.
        private float PoseTime(float time)
        {
            float slow = _profile.PoseSpeed;
            float played =
                (slow * time)
                + (
                    (_initialPoseSpeed - slow)
                    * PoseSlowSeconds
                    * (1f - Mathf.Exp(-time / PoseSlowSeconds))
                );
            float normalized = _poseStart + (played / _poseLength);
            if (_fromKiller && !_poseLoops)
            {
                normalized = Mathf.Min(normalized, Mathf.Max(_poseStart, MaxClipNormalizedTime));
            }

            return normalized;
        }

        // 애니메이션이 정한 머리 방향 위에 카메라를 노려보는 회전과 괴물별 꺾임·떨림을 더한다.
        // 실제 괴물에서 이어질 때는 공격 자세의 머리 방향에서 천천히 노려보는 방향으로 넘어간다.
        // 덮칠수록(progress) 얼굴이 카메라를 정면으로 본다. 괴물별 꺾임(_headEuler 피치·요)은 덮치는 동안 살아 있다가
        // 끝에서 1/4로 줄어 얼굴을 가리지 않는다. 롤(갸웃)은 얼굴을 가리지 않으므로 그대로 둔다.
        private void AimHead(float time, float act, float progress)
        {
            if (_head == null || _head == _model)
            {
                return;
            }

            float weight = _fromKiller
                ? Mathf.SmoothStep(0f, 1f, time / Mathf.Max(HeadAimRampSeconds, _lead))
                : 1f;
            var desired = (_viewer - _head.TransformPoint(_faceAnchorLocal)).normalized;
            var current = _head.TransformDirection(_headForwardLocal);
            var aim = Quaternion.Slerp(
                Quaternion.identity,
                Quaternion.FromToRotation(current, desired),
                Mathf.Lerp(_profile.HeadAim, 1f, progress) * weight
            );
            float twist = weight * (1f - (FinalTwistReduction * progress));
            float jitter =
                _profile.HeadJitterDegrees
                * (Mathf.PerlinNoise(_seed + 3f, act * _profile.HeadJitterRate) - 0.5f)
                * 2f;
            var right = Vector3.Cross(Vector3.up, desired);
            if (right.sqrMagnitude < 1e-4f)
            {
                right = _view * Vector3.right;
            }

            var tilt =
                Quaternion.AngleAxis((_profile.HeadEuler.z + jitter) * weight, desired)
                * Quaternion.AngleAxis(_profile.HeadEuler.x * twist, right.normalized)
                * Quaternion.AngleAxis(_profile.HeadEuler.y * twist, Vector3.up);
            _head.rotation = tilt * aim * _head.rotation;
        }

        // 곧게 펼 상체 뼈와 그 기본 자세(bind pose) 기준 로컬 회전. 부모 뼈도 같은 렌더러의 뼈여야 한다.
        private void CacheStraightenPose()
        {
            var names = (_profile.StraightenBones ?? string.Empty).Split(',');
            var bones = new List<Transform>();
            var rotations = new List<Quaternion>();
            foreach (var skinned in _model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var list = skinned.bones;
                var bindposes =
                    skinned.sharedMesh != null
                        ? skinned.sharedMesh.bindposes
                        : Array.Empty<Matrix4x4>();
                foreach (var raw in names)
                {
                    string name = raw.Trim();
                    int index = Array.FindIndex(list, bone => bone != null && bone.name == name);
                    if (
                        name.Length == 0
                        || index < 0
                        || index >= bindposes.Length
                        || bones.Contains(list[index])
                    )
                    {
                        continue;
                    }

                    int parent = Array.IndexOf(list, list[index].parent);
                    if (parent < 0 || parent >= bindposes.Length)
                    {
                        continue;
                    }

                    bones.Add(list[index]);
                    rotations.Add(
                        Quaternion.Inverse(bindposes[parent].inverse.rotation)
                            * bindposes[index].inverse.rotation
                    );
                }
            }

            _straightenBones = bones.ToArray();
            _straightenRotations = rotations.ToArray();
        }

        // 머리가 다가올수록 상체를 공격 자세에서 곧은 자세로 편다. 몸이 얼굴 뒤로 빠져 얼굴을 가리지 않는다.
        private void Straighten(float act)
        {
            if (_straightenBones.Length == 0)
            {
                return;
            }

            float rush = Mathf.Clamp01((act - _profile.PreRushSeconds) / _profile.RushSeconds);
            float weight = Mathf.SmoothStep(0f, 1f, rush);
            for (int i = 0; i < _straightenBones.Length; i++)
            {
                _straightenBones[i].localRotation = Quaternion.Slerp(
                    _straightenBones[i].localRotation,
                    _straightenRotations[i],
                    weight
                );
            }
        }

        private void CacheRestPose()
        {
            var bones = new List<Transform>();
            foreach (var group in _motionBones)
            {
                foreach (var bone in group)
                {
                    if (!bones.Contains(bone))
                    {
                        bones.Add(bone);
                    }
                }
            }

            _restBones = bones.ToArray();
            _restRotations = new Quaternion[_restBones.Length];
            for (int i = 0; i < _restBones.Length; i++)
            {
                _restRotations[i] = _restBones[i].localRotation;
            }
        }

        private Transform[][] ResolveMotionBones()
        {
            var all = _model.GetComponentsInChildren<Transform>(true);
            var motions = _profile.BoneMotions;
            var resolved = new Transform[motions.Length][];
            for (int i = 0; i < motions.Length; i++)
            {
                var found = new List<Transform>();
                foreach (var name in (motions[i].Bones ?? string.Empty).Split(','))
                {
                    string key = name.Trim();
                    if (key.Length == 0)
                    {
                        continue;
                    }

                    bool prefix = key.EndsWith("*");
                    string stem = prefix ? key.Substring(0, key.Length - 1) : key;
                    foreach (var bone in all)
                    {
                        bool match = prefix ? bone.name.StartsWith(stem) : bone.name == stem;
                        if (match && !found.Contains(bone))
                        {
                            found.Add(bone);
                        }
                    }
                }

                resolved[i] = found.ToArray();
            }

            return resolved;
        }

        // 애니메이터가 매 프레임 자세를 다시 쓰므로 누적되지 않는다. 회전축은 카메라 기준이라 모델마다 뼈 축이 달라도 같은 방향으로 움직인다.
        private void ApplyBoneMotions(float act)
        {
            var motions = _profile.BoneMotions;
            for (int i = 0; i < motions.Length; i++)
            {
                var motion = motions[i];
                float weight = MotionWeight(motion, act);
                if (weight <= 0f)
                {
                    continue;
                }

                var axis = (_view * motion.Axis).normalized;
                var bones = _motionBones[i];
                for (int b = 0; b < bones.Length; b++)
                {
                    var bone = bones[b];
                    switch (motion.Move)
                    {
                        case JumpscareBoneMove.Wave:
                            float wave = Mathf.Sin(
                                (act * motion.Frequency * 2f * Mathf.PI) + (b * motion.ChainPhase)
                            );
                            bone.rotation =
                                Quaternion.AngleAxis(motion.Degrees * wave * weight, axis)
                                * bone.rotation;
                            break;
                        case JumpscareBoneMove.Turn:
                            bone.rotation =
                                Quaternion.AngleAxis(motion.Degrees * weight, axis) * bone.rotation;
                            break;
                        case JumpscareBoneMove.Spasm:
                            float noise =
                                (
                                    Mathf.PerlinNoise(
                                        _seed + (b * 3.1f) + i,
                                        act * motion.Frequency
                                    ) - 0.5f
                                ) * 2f;
                            bone.rotation =
                                Quaternion.AngleAxis(motion.Degrees * noise * weight, axis)
                                * bone.rotation;
                            break;
                        case JumpscareBoneMove.Aim:
                            AimBone(bone, _viewer + (_view * motion.Axis), motion.Degrees, weight);
                            break;
                    }
                }
            }
        }

        private static float MotionWeight(JumpscareBoneMotion motion, float act)
        {
            if (act < motion.Start || act > motion.End)
            {
                return 0f;
            }

            if (motion.Ramp <= 0f)
            {
                return 1f;
            }

            float fadeIn = Mathf.Clamp01((act - motion.Start) / motion.Ramp);
            float fadeOut = Mathf.Clamp01((motion.End - act) / motion.Ramp);
            return Mathf.Min(fadeIn, fadeOut);
        }

        // 뼈 끝이 target을 향하도록 돌린다. maxDegrees보다 크게 꺾지 않는다.
        private static void AimBone(Transform bone, Vector3 target, float maxDegrees, float weight)
        {
            var tip = bone.childCount > 0 ? bone.GetChild(0).position - bone.position : bone.up;
            if (tip.sqrMagnitude < 1e-6f)
            {
                return;
            }

            var turn = Quaternion.FromToRotation(tip, target - bone.position);
            turn.ToAngleAxis(out float angle, out var axis);
            if (angle > 180f)
            {
                angle -= 360f;
            }

            float limited = Mathf.Clamp(angle, -maxDegrees, maxDegrees) * weight;
            bone.rotation = Quaternion.AngleAxis(limited, axis) * bone.rotation;
        }

        // 배경 카메라는 실제 월드를 그리므로, 그대로 두면 그 자리의 실제 괴물과 복제본이 함께 보여 두 마리처럼 보인다.
        // 이 카메라가 그리는 동안에만 실제 괴물 렌더러를 끄고 끝나면 되돌린다.
        // 실제 괴물 오브젝트·네트워크·다른 카메라(다른 플레이어 화면 포함)는 그대로다.
        private void HideRealMonstersFromView()
        {
            var renderers = new List<Renderer>();
            foreach (
                var monster in FindObjectsByType<Monster.MonsterBrain>(FindObjectsSortMode.None)
            )
            {
                renderers.AddRange(monster.GetComponentsInChildren<Renderer>(true));
            }

            _realMonsterRenderers = renderers.ToArray();
            _realMonsterWasOff = new bool[_realMonsterRenderers.Length];
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _worldCamera)
            {
                return;
            }

            if (_execution.FromHideout && _shot != null)
            {
                HideRenderers(_victimRenderers, _victimWasOff);
                _victimHidden = true;
                if (!_shotFramed)
                {
                    return;
                }
            }

            HideRenderers(_realMonsterRenderers, _realMonsterWasOff);
            _realMonstersHidden = true;
        }

        private static void HideRenderers(Renderer[] renderers, bool[] wasOff)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer != null)
                {
                    wasOff[i] = renderer.forceRenderingOff;
                    renderer.forceRenderingOff = true;
                }
            }
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _worldCamera)
            {
                RestoreRealMonsters();
            }
        }

        private void RestoreRealMonsters()
        {
            if (_victimHidden)
            {
                RestoreRenderers(_victimRenderers, _victimWasOff);
                _victimHidden = false;
            }

            if (_realMonstersHidden)
            {
                RestoreRenderers(_realMonsterRenderers, _realMonsterWasOff);
                _realMonstersHidden = false;
            }
        }

        private static void RestoreRenderers(Renderer[] renderers, bool[] wasOff)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].forceRenderingOff = wasOff[i];
                }
            }
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            RestoreRealMonsters();
            IsPlaying = false;
            if (_worldCamera != null)
            {
                _worldCamera.targetTexture = null;
            }

            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
            }

            if (_vignetteTexture != null)
            {
                Destroy(_vignetteTexture);
            }

            _neck?.Dispose();

            foreach (var material in _materials)
            {
                Destroy(material);
            }
        }
    }
}
