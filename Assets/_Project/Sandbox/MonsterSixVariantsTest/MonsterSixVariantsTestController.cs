using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Testing
{
    public sealed class MonsterSixVariantsTestController : MonoBehaviour
    {
        public enum AnimationKind
        {
            Idle,
            Walk,
            Run,
            Attack,
            SpecialAttack,
            CreepyCrawl,
            HandCrawl,
            SpecialChase,
            Chase,
        }

        [Serializable]
        public sealed class Variant
        {
            public string DisplayName;
            public GameObject ModelPrefab;
            public RuntimeAnimatorController Controller;
            public Texture2D AlbedoTexture;
            public string RigDescription;
            public string AvailabilityNote;
            public bool IsOfficeGirl;
            public bool IsSpiderCrab;
        }

        private static readonly string[] _animationNames =
        {
            "Idle",
            "Walk",
            "Run",
            "Attack",
            "SpecialAttack",
            "CreepyCrawl",
            "HandCrawl",
            "SpecialChase",
            "Chase",
        };

        [SerializeField]
        private Variant[] _variants;

        private readonly Dictionary<Transform, Quaternion> _officeAuxiliaryRestRotations = new();
        private GameObject _activeModel;
        private Animator _animator;
        private Camera _camera;
        private Bounds _modelBounds;
        private int _variantIndex;
        private AnimationKind _animationKind;
        private float _animationSpeed = 1f;
        private bool _paused;
        private float _yaw;
        private float _pitch = 10f;
        private float _distance = 4f;
        private float _defaultDistance = 4f;
        private int _officeAuxiliaryAngle;
        private string _runtimeMessage = string.Empty;
        private bool _moveForward;
        private Vector3 _cameraTargetOffset;

        private const float TreadmillHalfLength = 4f;

        public string ActiveVariantName =>
            _variants != null && _variants.Length > _variantIndex
                ? _variants[_variantIndex].DisplayName
                : string.Empty;

        public GameObject ActiveModel => _activeModel;

        public Animator ActiveAnimator => _animator;

        public void Configure(Variant[] variants)
        {
            _variants = variants;
        }

        public void SelectVariantForValidation(int index)
        {
            SelectVariant(index);
        }

        public void PlayAnimationForValidation(AnimationKind kind)
        {
            PlayAnimation(kind);
        }

        public string CaptureAnimationSnapshot()
        {
            if (_activeModel == null)
            {
                return "No active model";
            }

            var transformChecksum = 0f;
            foreach (var child in _activeModel.GetComponentsInChildren<Transform>(true))
            {
                var rotation = child.localRotation;
                transformChecksum +=
                    rotation.x + rotation.y * 2f + rotation.z * 3f + rotation.w * 4f;
            }

            var skinnedBounds = new Bounds(Vector3.zero, Vector3.zero);
            var hasSkinnedRenderer = false;
            foreach (
                var renderer in _activeModel.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            )
            {
                if (!hasSkinnedRenderer)
                {
                    skinnedBounds = renderer.bounds;
                    hasSkinnedRenderer = true;
                }
                else
                {
                    skinnedBounds.Encapsulate(renderer.bounds);
                }
            }

            return $"{ActiveVariantName}|{_animationKind}|bone={transformChecksum:F6}|skinned={hasSkinnedRenderer}|bounds={skinnedBounds.center:F4}/{skinnedBounds.size:F4}";
        }

        private void Start()
        {
            CreateObservationEnvironment();
            SelectVariant(0);
        }

        private void Update()
        {
            UpdateOrbitInput();
            KeepClipLooping();
        }

        private void LateUpdate()
        {
            WrapTreadmill();
            UpdateCameraTransform();
        }

        // Root motion moves the model toward the front camera; send it back once it leaves the strip.
        private void WrapTreadmill()
        {
            if (!_moveForward || _activeModel == null)
            {
                return;
            }

            var position = _activeModel.transform.position;
            if (
                Mathf.Abs(position.z) > TreadmillHalfLength
                || Mathf.Abs(position.x) > TreadmillHalfLength
            )
            {
                _activeModel.transform.SetPositionAndRotation(
                    new Vector3(0f, position.y, -TreadmillHalfLength),
                    Quaternion.identity
                );
            }
        }

        // Looping clips (including SpiderCrab's, whose import now sets Loop Time) repeat on their own.
        // One-shot clips such as attacks are replayed here so they can be watched repeatedly.
        private void KeepClipLooping()
        {
            if (_animator == null || !_animator.enabled || _paused || _animator.IsInTransition(0))
            {
                return;
            }

            var state = _animator.GetCurrentAnimatorStateInfo(0);
            if (!state.loop && state.normalizedTime >= 1f)
            {
                _animator.Play(_animationNames[(int)_animationKind], 0, 0f);
            }
        }

        private void OnGUI()
        {
            if (_variants == null || _variants.Length == 0)
            {
                GUI.Box(
                    new Rect(20f, 20f, 540f, 80f),
                    "테스트 데이터가 구성되지 않았습니다. 테스트 씬을 다시 생성하세요."
                );
                return;
            }

            DrawMonsterPanel();
            DrawAnimationPanel();
            DrawStatusPanel();
            DrawCameraHelp();
        }

        private void DrawMonsterPanel()
        {
            GUILayout.BeginArea(new Rect(16f, 16f, 260f, Screen.height - 32f), GUI.skin.box);
            GUILayout.Label("괴물 선택");
            for (var i = 0; i < _variants.Length; i++)
            {
                var previousColor = GUI.backgroundColor;
                if (i == _variantIndex)
                {
                    GUI.backgroundColor = new Color(0.55f, 0.85f, 1f);
                }

                if (GUILayout.Button($"{i + 1}. {_variants[i].DisplayName}", GUILayout.Height(30f)))
                {
                    SelectVariant(i);
                }

                GUI.backgroundColor = previousColor;
            }

            GUILayout.Space(12f);
            GUILayout.Label("카메라");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("정면"))
            {
                SetCameraPreset(180f, 8f);
            }

            if (GUILayout.Button("측면"))
            {
                SetCameraPreset(90f, 8f);
            }

            if (GUILayout.Button("후면"))
            {
                SetCameraPreset(0f, 8f);
            }

            GUILayout.EndHorizontal();
            if (GUILayout.Button("카메라 위치 초기화"))
            {
                ResetCamera();
            }

            GUILayout.EndArea();
        }

        private void DrawAnimationPanel()
        {
            GUILayout.BeginArea(
                new Rect(Screen.width - 286f, 16f, 270f, Screen.height - 32f),
                GUI.skin.box
            );
            GUILayout.Label("애니메이션");
            var variant = _variants[_variantIndex];
            for (var i = 0; i < _animationNames.Length; i++)
            {
                var supported = IsAnimationSupported((AnimationKind)i);
                GUI.enabled = supported;
                var label = supported ? _animationNames[i] : $"{_animationNames[i]} (미지원)";
                if (GUILayout.Button(label, GUILayout.Height(28f)))
                {
                    PlayAnimation((AnimationKind)i);
                }
            }

            GUI.enabled = true;
            GUILayout.Space(10f);
            if (GUILayout.Button("기본 자세 복귀"))
            {
                RestoreBasePose();
            }

            if (GUILayout.Button(_paused ? "애니메이션 재생" : "애니메이션 일시정지"))
            {
                SetPaused(!_paused);
            }

            GUILayout.Label("재생 속도");
            GUILayout.BeginHorizontal();
            DrawSpeedButton(0.5f);
            DrawSpeedButton(1f);
            DrawSpeedButton(1.5f);
            GUILayout.EndHorizontal();

            var hasRootMotion = _animator != null && _animator.isHuman;
            GUI.enabled = hasRootMotion;
            var moveLabel = "전진 이동 (Clip에 이동값 없음)";
            if (hasRootMotion)
            {
                moveLabel = _moveForward
                    ? "전진 이동: 켜짐 (Root Motion)"
                    : "전진 이동: 꺼짐 (제자리)";
            }

            if (GUILayout.Button(moveLabel))
            {
                SetMoveForward(!_moveForward);
            }

            GUI.enabled = true;

            if (variant.IsOfficeGirl)
            {
                GUILayout.Space(14f);
                GUILayout.Label("OfficeGirl 보조 Bone");
                GUILayout.Label("안전 범위만 제공: 0° / 5° / 10°");
                GUILayout.BeginHorizontal();
                DrawAuxiliaryButton(0);
                DrawAuxiliaryButton(5);
                DrawAuxiliaryButton(10);
                GUILayout.EndHorizontal();
            }

            GUILayout.EndArea();
        }

        private void DrawStatusPanel()
        {
            var variant = _variants[_variantIndex];
            GUILayout.BeginArea(
                new Rect(292f, 16f, Mathf.Max(360f, Screen.width - 594f), 236f),
                GUI.skin.box
            );
            GUILayout.Label($"현재 모델: {variant.DisplayName}");
            GUILayout.Label($"Rig: {variant.RigDescription}");
            GUILayout.Label($"실측 높이: {_modelBounds.size.y:F3} m");
            GUILayout.Label(
                $"현재 동작: {_animationNames[(int)_animationKind]} / 속도 {_animationSpeed:F1}x{(_paused ? " / 일시정지" : string.Empty)}"
            );
            GUILayout.Label(DescribeAnimatorState());
            if (!string.IsNullOrEmpty(variant.AvailabilityNote))
            {
                GUILayout.Label(variant.AvailabilityNote);
            }

            if (!string.IsNullOrEmpty(_runtimeMessage))
            {
                GUILayout.Label(_runtimeMessage);
            }

            GUILayout.EndArea();
        }

        private static void DrawCameraHelp()
        {
            GUI.Box(
                new Rect(292f, Screen.height - 74f, 430f, 58f),
                "마우스 오른쪽 드래그: 회전   휠: 확대/축소\nUI 버튼으로 정면·측면·후면 및 초기 위치를 선택할 수 있습니다."
            );
        }

        private void DrawSpeedButton(float speed)
        {
            var previousColor = GUI.backgroundColor;
            if (Mathf.Approximately(_animationSpeed, speed))
            {
                GUI.backgroundColor = new Color(0.55f, 0.85f, 1f);
            }

            if (GUILayout.Button($"{speed:F1}x"))
            {
                _animationSpeed = speed;
                ApplyAnimatorSpeed();
            }

            GUI.backgroundColor = previousColor;
        }

        private void DrawAuxiliaryButton(int angle)
        {
            var previousColor = GUI.backgroundColor;
            if (_officeAuxiliaryAngle == angle)
            {
                GUI.backgroundColor = new Color(0.75f, 0.55f, 0.9f);
            }

            if (GUILayout.Button($"{angle}°"))
            {
                ApplyOfficeAuxiliaryAngle(angle);
            }

            GUI.backgroundColor = previousColor;
        }

        private void SelectVariant(int index)
        {
            if (index < 0 || index >= _variants.Length)
            {
                return;
            }

            if (_activeModel != null)
            {
                _activeModel.SetActive(false);
                Destroy(_activeModel);
            }

            _variantIndex = index;
            _paused = false;
            _moveForward = false;
            _animationKind = AnimationKind.Idle;
            _officeAuxiliaryAngle = 0;
            _officeAuxiliaryRestRotations.Clear();
            _runtimeMessage = string.Empty;

            var variant = _variants[index];
            if (variant.ModelPrefab == null)
            {
                _runtimeMessage = "모델 파일을 불러올 수 없습니다.";
                return;
            }

            _activeModel = Instantiate(variant.ModelPrefab, Vector3.zero, Quaternion.identity);
            _activeModel.name = $"Preview_{variant.DisplayName}";
            ApplyPreviewMaterials(variant.AlbedoTexture);
            OrientModelForPreview(variant.IsSpiderCrab);
            _animator = _activeModel.GetComponentInChildren<Animator>(true);
            if (_animator != null && variant.Controller != null)
            {
                _animator.runtimeAnimatorController = variant.Controller;
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            CacheOfficeAuxiliaryBones(variant);

            if (IsAnimationSupported(AnimationKind.Idle))
            {
                PlayAnimation(AnimationKind.Idle);
            }
            else
            {
                RestoreBasePose();
            }

            // Ground after the first pose is applied; the bind pose sits higher than Idle.
            PlaceModelOnGround();
            FrameActiveModel(variant.IsSpiderCrab);
        }

        private void PlayAnimation(AnimationKind kind)
        {
            if (!IsAnimationSupported(kind))
            {
                _runtimeMessage =
                    $"{_animationNames[(int)kind]}: 사용할 Animation Clip이 없습니다.";
                return;
            }

            _animator.enabled = true;
            _animationKind = kind;
            _paused = false;
            ApplyAnimatorSpeed();
            _animator.Play(_animationNames[(int)kind], 0, 0f);
            _animator.Update(0f);
            _runtimeMessage = string.Empty;
        }

        private void RestoreBasePose()
        {
            if (_animator != null)
            {
                _animator.enabled = true;
                _animator.Rebind();
                _animator.Update(0f);
                _animator.enabled = false;
            }

            ApplyOfficeAuxiliaryAngle(0);
            _paused = true;
            _runtimeMessage = "기본 자세로 복귀했습니다.";
        }

        private void SetPaused(bool paused)
        {
            _paused = paused;
            if (_animator != null && !_animator.enabled && !paused)
            {
                PlayAnimation(_animationKind);
                return;
            }

            ApplyAnimatorSpeed();
        }

        private void ApplyAnimatorSpeed()
        {
            if (_animator != null)
            {
                _animator.speed = _paused ? 0f : _animationSpeed;
            }
        }

        private void CacheOfficeAuxiliaryBones(Variant variant)
        {
            if (!variant.IsOfficeGirl || _activeModel == null)
            {
                return;
            }

            foreach (var child in _activeModel.GetComponentsInChildren<Transform>(true))
            {
                if (
                    child.name.StartsWith("Hair_", StringComparison.Ordinal)
                    || child.name.StartsWith("SeeThroughBangs", StringComparison.Ordinal)
                    || child.name.StartsWith("Ribbon_", StringComparison.Ordinal)
                    || child.name.StartsWith("Tentacle_", StringComparison.Ordinal)
                )
                {
                    _officeAuxiliaryRestRotations[child] = child.localRotation;
                }
            }
        }

        private void ApplyOfficeAuxiliaryAngle(int angle)
        {
            _officeAuxiliaryAngle = angle;
            foreach (var pair in _officeAuxiliaryRestRotations)
            {
                if (pair.Key != null)
                {
                    pair.Key.localRotation =
                        pair.Value * Quaternion.AngleAxis(angle, Vector3.right);
                }
            }
        }

        private void CreateObservationEnvironment()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Observation Ground";
            ground.transform.localScale = new Vector3(4f, 1f, 4f);

            var groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            groundMaterial.color = new Color(0.16f, 0.18f, 0.2f);
            groundMaterial.mainTexture = CreateGridTexture();
            groundMaterial.mainTextureScale = new Vector2(80f, 80f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;

            var lightObject = new GameObject("Observation Directional Light");
            var directionalLight = lightObject.AddComponent<Light>();
            directionalLight.type = LightType.Directional;
            directionalLight.intensity = 0.85f;
            lightObject.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

            var fillObject = new GameObject("Observation Fill Light");
            var fillLight = fillObject.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.range = 15f;
            fillLight.intensity = 2.5f;
            fillObject.transform.position = new Vector3(-3f, 3f, -3f);

            // Fills the screen behind the panels; the observation camera only draws the middle gap.
            var backdrop = new GameObject("Observation Backdrop").AddComponent<Camera>();
            backdrop.clearFlags = CameraClearFlags.SolidColor;
            backdrop.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
            backdrop.cullingMask = 0;
            backdrop.depth = -10f;

            var cameraObject = new GameObject("Observation Camera");
            _camera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
            _camera.fieldOfView = 42f;
            _camera.nearClipPlane = 0.03f;
            cameraObject.tag = "MainCamera";
            FitViewportBetweenPanels();
        }

        private void ApplyPreviewMaterials(Texture2D albedoTexture)
        {
            if (_activeModel == null || albedoTexture == null)
            {
                return;
            }

            foreach (var renderer in _activeModel.GetComponentsInChildren<Renderer>(true))
            {
                var sourceMaterials = renderer.sharedMaterials;
                var previewMaterials = new Material[sourceMaterials.Length];
                for (var i = 0; i < sourceMaterials.Length; i++)
                {
                    var source = sourceMaterials[i];
                    var material =
                        source != null
                            ? new Material(source)
                            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    material.name = $"{renderer.name} Preview Material";
                    material.mainTexture = albedoTexture;
                    material.color = Color.white;
                    previewMaterials[i] = material;
                }

                renderer.materials = previewMaterials;
            }
        }

        private void OrientModelForPreview(bool isSpiderCrab)
        {
            if (_activeModel == null || isSpiderCrab)
            {
                return;
            }

            var bounds = CalculateBounds(_activeModel);
            if (bounds.size.z > bounds.size.y * 1.2f)
            {
                _activeModel.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            }
        }

        private void SetMoveForward(bool moveForward)
        {
            _moveForward = moveForward;
            if (_animator != null)
            {
                _animator.applyRootMotion = moveForward;
            }

            if (_activeModel != null)
            {
                var position = _activeModel.transform.position;
                _activeModel.transform.position = new Vector3(
                    0f,
                    position.y,
                    moveForward ? -TreadmillHalfLength : 0f
                );
                _activeModel.transform.rotation = Quaternion.identity;
            }
        }

        // 0.5 m grid lines make foot sliding against the floor visible.
        private static Texture2D CreateGridTexture()
        {
            const int Size = 64;
            var texture = new Texture2D(Size, Size)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var line = x < 2 || y < 2;
                    texture.SetPixel(x, y, line ? new Color(0.55f, 0.6f, 0.65f) : Color.white);
                }
            }

            texture.Apply();
            return texture;
        }

        private void PlaceModelOnGround()
        {
            if (_activeModel == null)
            {
                return;
            }

            var bounds = CalculateBounds(_activeModel);
            var lowestY = CalculateLowestPointY(_activeModel, bounds.min.y);
            _activeModel.transform.position -= new Vector3(
                bounds.center.x,
                lowestY,
                bounds.center.z
            );
            _modelBounds = CalculateBounds(_activeModel);
        }

        // Imported skinned bounds are padded, so ground on the posed vertices instead.
        private static float CalculateLowestPointY(GameObject root, float fallback)
        {
            var skinnedRenderers = root.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skinnedRenderers.Length == 0)
            {
                return fallback;
            }

            var lowestY = float.MaxValue;
            var bakedMesh = new Mesh();
            foreach (var renderer in skinnedRenderers)
            {
                renderer.BakeMesh(bakedMesh, true);
                var localToWorld = renderer.transform.localToWorldMatrix;
                foreach (var vertex in bakedMesh.vertices)
                {
                    lowestY = Mathf.Min(lowestY, localToWorld.MultiplyPoint3x4(vertex).y);
                }
            }

            Destroy(bakedMesh);
            return lowestY;
        }

        private void FrameActiveModel(bool isSpiderCrab)
        {
            _modelBounds = CalculateBounds(_activeModel);
            _cameraTargetOffset = _modelBounds.center - _activeModel.transform.position;
            var verticalDistance =
                _modelBounds.size.y / (2f * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad));
            var horizontalFov =
                2f
                * Mathf.Atan(
                    Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * _camera.aspect
                );
            var horizontalDistance = _modelBounds.size.x / (2f * Mathf.Tan(horizontalFov * 0.5f));
            var margin = isSpiderCrab ? 1.55f : 1.3f;
            _defaultDistance = Mathf.Max(verticalDistance, horizontalDistance) * margin;
            _defaultDistance = Mathf.Max(_defaultDistance, 2f);
            ResetCamera();
        }

        private static Bounds CalculateBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return new Bounds(root.transform.position, Vector3.one);
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        private void UpdateOrbitInput()
        {
            if (Input.GetMouseButton(1))
            {
                _yaw += Input.GetAxis("Mouse X") * 4f;
                _pitch -= Input.GetAxis("Mouse Y") * 3f;
                _pitch = Mathf.Clamp(_pitch, -25f, 75f);
            }

            var scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.001f)
            {
                _distance *= 1f - scroll * 0.08f;
                _distance = Mathf.Clamp(
                    _distance,
                    _defaultDistance * 0.45f,
                    _defaultDistance * 2.5f
                );
            }
        }

        // Draw the monster only in the gap between the side panels, the status box and the help box,
        // so no panel covers the head or feet.
        private void FitViewportBetweenPanels()
        {
            const float Left = 292f;
            const float Right = 302f;
            const float Top = 262f;
            const float Bottom = 82f;
            var width = Mathf.Max(1f, Screen.width - Left - Right);
            var height = Mathf.Max(1f, Screen.height - Top - Bottom);
            _camera.rect = new Rect(
                Left / Screen.width,
                Bottom / Screen.height,
                width / Screen.width,
                height / Screen.height
            );
        }

        private void UpdateCameraTransform()
        {
            if (_camera == null)
            {
                return;
            }

            FitViewportBetweenPanels();
            var target =
                _activeModel != null
                    ? _activeModel.transform.position + _cameraTargetOffset
                    : _modelBounds.center;
            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            _camera.transform.position = target + rotation * new Vector3(0f, 0f, -_distance);
            _camera.transform.LookAt(target);
        }

        private void SetCameraPreset(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = pitch;
            _distance = _defaultDistance;
        }

        private void ResetCamera()
        {
            SetCameraPreset(180f, 8f);
        }

        // A motion is offered only when this monster's controller has a state with that name.
        private bool IsAnimationSupported(AnimationKind kind)
        {
            return _animator != null
                && _animator.runtimeAnimatorController != null
                && _animator.HasState(0, Animator.StringToHash(_animationNames[(int)kind]));
        }

        private string DescribeAnimatorState()
        {
            if (
                _animator == null
                || !_animator.enabled
                || _animator.runtimeAnimatorController == null
            )
            {
                return "Animator: 정지 (기본 자세)";
            }

            var state = _animator.GetCurrentAnimatorStateInfo(0);
            var clips = _animator.GetCurrentAnimatorClipInfo(0);
            var clip = clips.Length > 0 ? clips[0].clip : null;
            var clipName = clip != null ? clip.name : "없음";
            return $"Clip: {clipName} / 진행 {state.normalizedTime % 1f:P0} / 반복 {state.normalizedTime:F1}회";
        }
    }
}
