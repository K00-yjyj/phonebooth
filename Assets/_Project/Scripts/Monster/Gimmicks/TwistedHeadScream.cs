using System.Collections.Generic;
using FactoryEscape.Audio;
using FactoryEscape.Items;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // TwistedHead 괴물의 대표 기술 "외눈 비명"(S15P31E107-586).
    // 손전등 빛이 가까이서 괴물에 닿으면 고개를 젖히며 숨을 들이쉬고(예고) 비명을 지른다. 비명 순간 주변 조명이
    // 꺼지고 손전등은 약하게 깜빡인다. 예고·비명 동안 괴물은 멈춰 있어 도망칠 틈이 생기고, 정전 동안에는 눈 대신
    // 귀로 쫓는다(청각 2배, 2 m 안은 무조건, 정전 중 괴물을 다시 비추면 바로 들킴).
    // 판정은 서버가 하고, 연출(소리·고개·조명)은 서버 시각을 받아 모든 피어가 같은 타임라인으로 돌린다.
    // 괴물 AI(MonsterBrain·MonsterVision)는 고치지 않는다. 멈춤은 기존 응시(ReportSuspicion), 눈 막기는
    // MonsterVision을 잠깐 끄는 것으로 한다. 끄는 동안 MonsterVision.Visible(매치 로그용)은 마지막 값으로 남는다.
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class TwistedHeadScream : NetworkBehaviour
    {
        // 정전 중 괴물을 다시 비췄는지 볼 때도 같은 거리를 쓴다.
        [SerializeField]
        private float _triggerDistance = 12f;

        [SerializeField]
        private float _telegraphSeconds = 1f;

        [SerializeField]
        private float _screamSeconds = 1.5f;

        // 비명이 끝난 뒤 괴물이 눈 없이 귀로 쫓는 시간. 조명은 비명 시작부터 이 시간이 끝날 때까지 꺼져 있다.
        [SerializeField]
        private float _blackoutSeconds = 3f;

        [SerializeField]
        private float _blackoutRadius = 10f;

        // 발동 순간부터 센다.
        [SerializeField]
        private float _cooldownSeconds = 30f;

        // 정전 중에는 이 배수만큼 먼 소리도 듣는다.
        [SerializeField]
        private float _blackoutHearingScale = 2f;

        // 정전 중 이 거리 안이면 소리와 상관없이 알아챈다.
        [SerializeField]
        private float _blackoutSenseDistance = 2f;

        // 정전 중 손전등 밝기 배율 범위. 바로 앞만 보이게 약하게 깜빡인다.
        [SerializeField]
        private Vector2 _flashlightFlicker = new Vector2(0.03f, 0.2f);

        [SerializeField]
        private float _headTiltDegrees = 40f;

        [SerializeField]
        private AudioClip _screamClip;

        [SerializeField]
        private float _screamVolume = 1f;

        // 괴물 청각(MonsterHearing)과 같은 에셋. 정전 중 청각을 넓힐 때 쓴다.
        [SerializeField]
        private NoiseSettings _noiseSettings;

        private readonly List<Light> _mapLights = new();
        private readonly List<float> _mapIntensities = new();
        private readonly List<Light> _flashlightLights = new();

        private MonsterBrain _brain;
        private MonsterVision _vision;
        private Animator _animator;
        private Transform _neck;
        private Transform _head;
        private AudioSource _source;

        // 서버 전용.
        private MonsterTarget _shiner;
        private Vector3 _shinePosition;
        private float _readyTime;
        private bool _chasedAfterScream;

        // 모든 피어. 비명 타임라인의 시작 시각(이 피어의 Time.time 기준)과 정전 중심. 음수면 진행 중이 아니다.
        private float _startTime = -1f;
        private Vector3 _center;
        private bool _lightsOut;

        private float TelegraphEnd => _startTime + _telegraphSeconds;
        private float ScreamEnd => TelegraphEnd + _screamSeconds;
        private float BlackoutEnd => ScreamEnd + _blackoutSeconds;

        private bool IsActive => _startTime >= 0f;

        // 머리 돌리기(TwistedHeadLookBack)가 비명과 겹치지 않게 본다.
        public bool IsScreaming => IsActive;

        private bool IsServerSide => IsServer || !IsSpawned;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _vision = GetComponent<MonsterVision>();
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _animator.isHuman)
            {
                _neck = _animator.GetBoneTransform(HumanBodyBones.Neck);
                _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            }

            _source = CreateSource();
        }

        private void OnEnable()
        {
            NoiseEvents.Emitted += OnNoise;
        }

        private void OnDisable()
        {
            NoiseEvents.Emitted -= OnNoise;
            RestoreLights();
            if (_vision != null)
            {
                _vision.enabled = true;
            }

            _startTime = -1f;
        }

        private void Update()
        {
            if (IsServerSide && _brain.enabled)
            {
                UpdateServer();
            }

            if (IsActive && !_lightsOut && Time.time >= TelegraphEnd && Time.time < BlackoutEnd)
            {
                TurnLightsOut();
            }

            if (IsActive && Time.time >= BlackoutEnd)
            {
                EndScream();
            }
        }

        private void LateUpdate()
        {
            if (!IsActive)
            {
                return;
            }

            TiltHead();
            if (_lightsOut)
            {
                KeepLightsOut();
            }
        }

        private void UpdateServer()
        {
            if (!IsActive)
            {
                MonsterTarget lit =
                    Time.time >= _readyTime && !_brain.IsInVent ? FindShiner() : null;
                if (lit != null)
                {
                    BeginScream(lit);
                }

                return;
            }

            // 예고·비명 동안 비춘 사람 쪽을 보고 멈춰 선다(응시는 매 프레임 다시 걸어야 이어진다).
            if (Time.time < ScreamEnd)
            {
                _brain.ReportSuspicion(_shiner != null ? _shiner.Position : _shinePosition);
                return;
            }

            if (!_chasedAfterScream)
            {
                _chasedAfterScream = true;
                _brain.HearNoise(_shinePosition);
            }

            SenseInBlackout();
        }

        // 테스트용: 플레이 중 Inspector에서 컴포넌트 우클릭으로 손전등 없이 바로 비명을 지르게 한다.
        // 가장 가까운 산 사람을 비춘 사람으로 친다. 서버(호스트)에서만 동작한다.
        [ContextMenu("Test Scream")]
        private void TestScream()
        {
            if (!Application.isPlaying || !IsServerSide || IsActive)
            {
                return;
            }

            MonsterTarget nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                float distance = Vector3.Distance(transform.position, target.Position);
                if (target.IsAlive && distance < nearestDistance)
                {
                    nearest = target;
                    nearestDistance = distance;
                }
            }

            if (nearest != null)
            {
                BeginScream(nearest);
            }
        }

        private void BeginScream(MonsterTarget shiner)
        {
            _shiner = shiner;
            _shinePosition = shiner.Position;
            _chasedAfterScream = false;
            _readyTime = Time.time + _cooldownSeconds;
            Debug.Log(
                $"[TwistedHeadScream] 손전등에 비춰 비명 시작: 거리 "
                    + $"{Vector3.Distance(transform.position, shiner.Position):0.0}m",
                this
            );

            if (IsSpawned)
            {
                ScreamRpc(NetworkManager.ServerTime.Time, transform.position);
            }
            else
            {
                StartTimeline(0f, transform.position);
            }
        }

        [Rpc(SendTo.Everyone)]
        private void ScreamRpc(double serverStartTime, Vector3 center)
        {
            float elapsed = (float)(NetworkManager.ServerTime.Time - serverStartTime);
            StartTimeline(Mathf.Max(0f, elapsed), center);
        }

        private void StartTimeline(float elapsed, Vector3 center)
        {
            _startTime = Time.time - elapsed;
            _center = center;
            if (_screamClip != null && elapsed < _telegraphSeconds)
            {
                _source.clip = _screamClip;
                _source.volume = _screamVolume;
                _source.time = Mathf.Min(elapsed, _screamClip.length - 0.01f);
                _source.Play();
            }
        }

        // 손전등 불빛이 괴물 몸에 닿은 가장 가까운 산 사람. MonsterVision의 불빛 판정과 같은 각도를 쓰고 거리만 짧다.
        private MonsterTarget FindShiner()
        {
            Vector3 eye = transform.position + Vector3.up * _brain.Settings.EyeHeight;
            MonsterTarget nearest = null;
            float nearestDistance = _triggerDistance;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive || !target.IsFlashlightOn)
                {
                    continue;
                }

                Vector3 light = target.Position + Vector3.up * _brain.Settings.TargetHeight;
                Vector3 toTarget = light - eye;
                float distance = toTarget.magnitude;
                if (
                    distance > nearestDistance
                    || Vector3.Angle(target.FlashlightForward, -toTarget)
                        > _brain.Settings.FlashlightAngle * 0.5f
                    || IsBlocked(eye, light, target)
                )
                {
                    continue;
                }

                nearest = target;
                nearestDistance = distance;
            }

            return nearest;
        }

        private bool IsBlocked(Vector3 eye, Vector3 point, MonsterTarget target)
        {
            return Physics.Linecast(
                    eye,
                    point,
                    out RaycastHit hit,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                && !hit.transform.IsChildOf(target.transform)
                && !hit.transform.IsChildOf(transform);
        }

        // 정전 중에는 눈이 없다. 바로 옆이거나, 다시 괴물을 비추면 알아챈다.
        private void SenseInBlackout()
        {
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive)
                {
                    continue;
                }

                Vector3 offset = target.Position - transform.position;
                bool touching =
                    offset.sqrMagnitude <= _blackoutSenseDistance * _blackoutSenseDistance;
                bool shining = target.IsFlashlightOn && target == FindShiner();
                if (touching || shining)
                {
                    _brain.ReportTargetVisible(target);
                }
            }
        }

        // 정전 중에는 평소보다 먼 소리도 듣는다. 듣는 자리를 소리 쪽으로 당겨 거리만 줄여 판정한다.
        // 평소 거리 안의 소리는 MonsterHearing이 이미 넘기므로 여기서는 그보다 먼 소리만 더한다.
        private void OnNoise(NoiseEvent noise)
        {
            if (
                !IsServerSide
                || !_brain.enabled
                || !IsActive
                || Time.time < ScreamEnd
                || _noiseSettings == null
            )
            {
                return;
            }

            Vector3 listener = transform.position;
            if (_noiseSettings.CanHear(noise, listener, _brain.Floor))
            {
                return;
            }

            Vector3 closer = Vector3.Lerp(
                listener,
                noise.Position,
                1f - 1f / _blackoutHearingScale
            );
            if (_noiseSettings.CanHear(noise, closer, _brain.Floor))
            {
                _brain.HearNoise(noise.Position);
            }
        }

        // 맵 조명은 세기만 0으로 둔다. enabled는 층 컬링(FloorCulling)이 쓰므로 건드리지 않는다.
        private void TurnLightsOut()
        {
            _lightsOut = true;
            if (IsServerSide && _vision != null)
            {
                _vision.enabled = false;
            }

            GameObject map = GameObject.Find("GeneratedMap");
            if (map != null)
            {
                foreach (Light light in map.GetComponentsInChildren<Light>(true))
                {
                    if (IsNear(light.transform.position))
                    {
                        _mapLights.Add(light);
                        _mapIntensities.Add(light.intensity);
                    }
                }
            }

            foreach (
                FlashlightModel model in FindObjectsByType<FlashlightModel>(
                    FindObjectsSortMode.None
                )
            )
            {
                if (IsNear(model.transform.position))
                {
                    _flashlightLights.AddRange(model.GetComponentsInChildren<Light>(true));
                }
            }
        }

        // 손전등 기능(Flashlights)이 매 프레임 세기를 다시 정하므로 그 뒤(LateUpdate)에 줄인다.
        private void KeepLightsOut()
        {
            foreach (Light light in _mapLights)
            {
                if (light != null)
                {
                    light.intensity = 0f;
                }
            }

            foreach (Light light in _flashlightLights)
            {
                if (light != null)
                {
                    light.intensity *= Random.Range(_flashlightFlicker.x, _flashlightFlicker.y);
                }
            }
        }

        private void RestoreLights()
        {
            for (int i = 0; i < _mapLights.Count; i++)
            {
                if (_mapLights[i] != null)
                {
                    _mapLights[i].intensity = _mapIntensities[i];
                }
            }

            _mapLights.Clear();
            _mapIntensities.Clear();
            _flashlightLights.Clear();
            _lightsOut = false;
        }

        private void EndScream()
        {
            RestoreLights();
            if (IsServerSide && _vision != null)
            {
                _vision.enabled = true;
            }

            _startTime = -1f;
            _shiner = null;
        }

        private bool IsNear(Vector3 position)
        {
            return (position - _center).sqrMagnitude <= _blackoutRadius * _blackoutRadius;
        }

        // 애니메이터가 자세를 정한 뒤 목·머리를 뒤로 젖힌다. 예고 동안 젖히고, 비명 동안 떨며 버티고, 정전 초반에 돌아온다.
        private void TiltHead()
        {
            if (_head == null)
            {
                return;
            }

            float now = Time.time;
            float amount;
            if (now < TelegraphEnd)
            {
                amount = Mathf.SmoothStep(0f, 1f, (now - _startTime) / _telegraphSeconds);
            }
            else if (now < ScreamEnd)
            {
                amount = 1f + Mathf.Sin(now * 60f) * 0.06f;
            }
            else
            {
                amount = Mathf.Clamp01(1f - (now - ScreamEnd) / 0.4f);
            }

            if (amount <= 0f)
            {
                return;
            }

            Vector3 axis = transform.right;
            if (_neck != null)
            {
                _neck.rotation =
                    Quaternion.AngleAxis(-_headTiltDegrees * 0.4f * amount, axis) * _neck.rotation;
            }

            _head.rotation =
                Quaternion.AngleAxis(-_headTiltDegrees * 0.6f * amount, axis) * _head.rotation;
        }

        private AudioSource CreateSource()
        {
            var sourceObject = new GameObject("TwistedHeadScream");
            sourceObject.transform.SetParent(transform, false);
            sourceObject.transform.localPosition = Vector3.up * 2f;

            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.spatialize = true;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = 40f;
            source.dopplerLevel = 0f;
            sourceObject.AddComponent<AudioVolumeBinding>();
            return source;
        }
    }
}
