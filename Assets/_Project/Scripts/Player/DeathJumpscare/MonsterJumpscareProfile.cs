using System;
using UnityEngine;

namespace FactoryEscape.Player
{
    // 괴물 한 종의 사망 점프스케어: 어떤 모델이 어떤 자세로, 어디서, 얼마나 빨리 사망자 화면으로 달려들고 머리를 어떻게 돌리는지.
    // 위치는 점프스케어 카메라 기준(x 오른쪽, y 위, z 앞)이며 늘 괴물 머리 뼈 위치를 뜻한다.
    [CreateAssetMenu(
        menuName = "Factory Escape/Monster Death Jumpscare",
        fileName = "MonsterJumpscare"
    )]
    public sealed class MonsterJumpscareProfile : ScriptableObject
    {
        [Header("Model")]
        [SerializeField]
        private GameObject _model;

        // 켜면 실제 게임에서는 죽인 괴물 인스턴스를 그대로 복사해 쓴다(같은 모델·머티리얼·크기·Animator·그 순간 자세).
        // 실제 괴물과 다른 전용 모델(머리카락 촉수 등)이 필요할 때만 끈다. 미리보기처럼 죽인 괴물이 없으면 _model을 쓴다.
        [SerializeField]
        private bool _modelFromKiller = true;

        // 켜면 몸은 공격한 자리에 그대로 서 있고 머리·목·머리카락만 다가온다(카메라를 끌어오는 연출 포함).
        [SerializeField]
        private bool _planted;

        // 측면·후면 공격에서 시점이 이 비율만큼 돌아간 뒤에 연출 시간이 흐른다. 머리카락처럼 회전 중에 날아오는 것이 보여야 하면 낮춘다.
        [SerializeField, Range(0f, 1f)]
        private float _turnLead = 0.55f;

        // 있으면 목을 늘이는 전용 가중치(JumpscareNeckReach, Editor에서 굽는다). 몸은 제자리, 목만 머리를 끝점까지 뻗는다.
        [SerializeField]
        private TextAsset _neckWeights;

        // 늘일 원래 목 뼈(아래부터, 쉼표로 구분). 머리는 _headBone이다.
        [SerializeField]
        private string _neckBones;

        // 머리가 다가오는 동안 기본 자세(bind pose)로 곧게 펼 상체 뼈(쉼표로 구분). 골반·다리는 그대로다.
        // 공격 자세로 숙인 가슴·어깨가 얼굴보다 카메라에 가까워 화면을 가리는 괴물(LongNeck)에 쓴다.
        [SerializeField]
        private string _straightenBones;

        // 있으면 모든 렌더러에 씌운다. 테스트 씬 괴물 모델은 Albedo가 연결되지 않은 채 임포트된다.
        [SerializeField]
        private Texture2D _albedo;

        [SerializeField]
        private RuntimeAnimatorController _controller;

        [SerializeField]
        private string _poseState = "Attack";

        [SerializeField, Range(0f, 1f)]
        private float _poseTime = 0.3f;

        // 자세가 굳어 보이지 않게 천천히 계속 재생한다.
        [SerializeField, Min(0f)]
        private float _poseSpeed = 0.25f;

        // Generic 리그는 Humanoid 머리가 없으므로 얼굴이 달린 뼈 이름을 적는다.
        [SerializeField]
        private string _headBone;

        [SerializeField, Min(0.1f)]
        private float _modelScale = 1f;

        // 미리보기(죽인 괴물 없음)에서만 쓰는 머리 출발점. 실제 게임은 죽인 괴물의 머리 자리에서 출발한다.
        [Header("Rush")]
        [SerializeField]
        private Vector3 _startOffset = new Vector3(0.4f, -0.25f, 2.4f);

        [SerializeField]
        private Vector3 _endOffset = new Vector3(0f, -0.04f, 0.32f);

        // 달려들기 전에 시작 위치에서 머무는 시간. 이동 없이 뼈 움직임(머리카락·다리 찌르기, 멈칫)만 보인다.
        [SerializeField, Min(0f)]
        private float _preRushSeconds;

        [SerializeField, Min(0.02f)]
        private float _rushSeconds = 0.2f;

        // 켜면 괴물은 시작 위치에 그대로 있고 카메라(플레이어)가 괴물 앞으로 끌려간다. 끄면 괴물이 달려온다.
        [SerializeField]
        private bool _pullViewer;

        // 클수록 처음엔 머뭇거리다 마지막에 한꺼번에 덮친다.
        [SerializeField, Min(1f)]
        private float _rushSharpness = 3f;

        [SerializeField, Min(0f)]
        private float _holdSeconds = 1.1f;

        // 멈춘 동안 카메라 쪽으로 더 다가오는 거리(m).
        [SerializeField]
        private float _holdLean = 0.04f;

        // 카메라를 바라본 몸에 더하는 회전(도).
        [SerializeField]
        private Vector3 _bodyEuler;

        // 시간 구간마다 실제 뼈를 돌리는 괴물별 움직임(목 굽이침, 머리카락·다리 찌르기, 턱 벌리기, 경련).
        [SerializeField]
        private JumpscareBoneMotion[] _boneMotions = Array.Empty<JumpscareBoneMotion>();

        [Header("Head")]
        [SerializeField, Range(0f, 1f)]
        private float _headAim = 0.85f;

        // 기본 자세(bind pose)에서 얼굴 정면이 향하는 모델 기준 방향. 머리를 카메라로 돌릴 때 이 방향이 카메라를 향한다.
        // 모델마다 다를 수 있으므로 JumpscareFaceAxisCheck로 찍어 확인한 값을 넣는다(현재 7종 모두 +Z).
        [SerializeField]
        private Vector3 _faceForward = Vector3.forward;

        // 얼굴 기준점(눈·코·입 부근 얼굴 정점 중심)과 얼굴 정면 방향. 머리 뼈 기준이며 메시에서 굽는다
        // (Factory Escape/Testing/Bake Monster Face Anchors). 머리 뼈 축을 얼굴 방향으로 가정하지 않기 위해 쓴다.
        [SerializeField]
        private Vector3 _faceAnchor;

        [SerializeField]
        private Vector3 _faceNormal;

        // 마지막에 카메라에서 얼굴 기준점까지 거리(m). 이보다 가까우면 얼굴 표면이 화면을 덮어 눈·입을 알아볼 수 없다.
        [SerializeField, Min(0.2f)]
        private float _faceDistance = 0.45f;

        // 머리가 카메라를 향한 뒤 더하는 피치·요·롤(도).
        [SerializeField]
        private Vector3 _headEuler;

        [SerializeField, Min(0f)]
        private float _headJitterDegrees = 5f;

        [SerializeField, Min(0f)]
        private float _headJitterRate = 18f;

        [Header("Camera")]
        [SerializeField, Min(0f)]
        private float _shakeDegrees = 2.5f;

        [SerializeField]
        private float _fovKick = -10f;

        [Header("Light")]
        [SerializeField]
        private Color _lightColor = new Color(1f, 0.82f, 0.7f);

        [SerializeField, Min(0f)]
        private float _lightIntensity = 0.8f;

        [Header("Sound")]
        [SerializeField]
        private AudioClip _scream;

        [SerializeField, Range(0.3f, 2f)]
        private float _screamPitch = 1f;

        [SerializeField, Range(0f, 1f)]
        private float _screamVolume = 1f;

        public GameObject Model => _model;
        public bool ModelFromKiller => _modelFromKiller;
        public bool Planted => _planted;
        public float TurnLead => _turnLead;
        public TextAsset NeckWeights => _neckWeights;
        public string NeckBones => _neckBones;
        public string StraightenBones => _straightenBones;
        public Texture2D Albedo => _albedo;
        public RuntimeAnimatorController Controller => _controller;
        public string PoseState => _poseState;
        public float PoseTime => _poseTime;
        public float PoseSpeed => _poseSpeed;
        public string HeadBone => _headBone;
        public float ModelScale => _modelScale;
        public Vector3 StartOffset => _startOffset;
        public Vector3 EndOffset => _endOffset;
        public float PreRushSeconds => _preRushSeconds;
        public float RushSeconds => _rushSeconds;
        public bool PullViewer => _pullViewer;
        public JumpscareBoneMotion[] BoneMotions => _boneMotions;
        public float RushSharpness => _rushSharpness;
        public float HoldSeconds => _holdSeconds;
        public float HoldLean => _holdLean;
        public Vector3 BodyEuler => _bodyEuler;
        public float HeadAim => _headAim;
        public Vector3 FaceForward => _faceForward;
        public bool HasFaceAnchor => _faceNormal.sqrMagnitude > 0.5f;
        public Vector3 FaceAnchor => _faceAnchor;
        public Vector3 FaceNormal => _faceNormal;
        public float FaceDistance => _faceDistance;
        public Vector3 HeadEuler => _headEuler;
        public float HeadJitterDegrees => _headJitterDegrees;
        public float HeadJitterRate => _headJitterRate;
        public float ShakeDegrees => _shakeDegrees;
        public float FovKick => _fovKick;
        public Color LightColor => _lightColor;
        public float LightIntensity => _lightIntensity;
        public AudioClip Scream => _scream;
        public float ScreamPitch => _screamPitch;
        public float ScreamVolume => _screamVolume;
    }

    public enum JumpscareBoneMove
    {
        // 축을 중심으로 뼈마다 위상을 밀어 가며 흔든다(뱀처럼 굽이침).
        Wave,

        // 축을 중심으로 정해진 각도만큼 꺾는다.
        Turn,

        // 뼈 끝(첫 자식 방향)을 카메라 앞 지점으로 겨눈다. Axis는 그 지점의 카메라 기준 위치다.
        Aim,

        // 축을 중심으로 불규칙하게 떤다(경련).
        Spasm,
    }

    [Serializable]
    public struct JumpscareBoneMotion
    {
        // 쉼표로 구분한 뼈 이름. 끝이 *이면 그 이름으로 시작하는 뼈를 모두 고른다.
        public string Bones;
        public JumpscareBoneMove Move;

        // 카메라 기준 회전축(x 오른쪽, y 위, z 앞). Aim에서는 겨눌 지점이다.
        public Vector3 Axis;
        public float Degrees;
        public float Frequency;

        // Wave에서 뒤 뼈일수록 밀리는 위상(라디안).
        public float ChainPhase;

        // 점프스케어 시작부터의 초. Ramp 동안 들어오고 끝에서 Ramp 동안 빠진다.
        public float Start;
        public float End;
        public float Ramp;
    }
}
