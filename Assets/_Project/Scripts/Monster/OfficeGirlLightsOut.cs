using System.Collections.Generic;
using FactoryEscape.Escape;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 오피스녀 괴물 등 뒤(_reach)와 바로 앞(_frontReach)의 조명(방·복도)을 한 번에 끄고, 얼마 뒤 깜빡이며 다시 켠다.
    // 서버는 지금 끄는 중인지(주기 중 일부 시간, 추격 중 제외)만 보내고, 조명은 피어마다 동기화된 괴물 위치로 각자 끈다.
    // 꺼지는 순간은 피어마다 조금 다를 수 있다.
    // 조명은 enabled 대신 intensity로 끈다. enabled는 FloorCulling이 다른 층 조명을 끄고 켜는 데 쓴다.
    // 백룸 맵은 조명 대신 환경광을 써서 이 방식으로는 어두워지지 않는다.
    // 전화부스는 GeneratedMap 밖에 따로 스폰되므로 따로 찾는다. 부스의 간판·화면·경광등 발광은 부스 스크립트가
    // 매 프레임 다시 칠하므로, 꺼진 동안 LateUpdate에서 검게 덮고 켤 때 꺼지기 직전 상태로 돌린다.
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class OfficeGirlLightsOut : NetworkBehaviour
    {
        private const float ScanInterval = 0.1f;
        private const float MapSearchInterval = 1f;

        // 괴물 발 기준으로 이 높이 안의 조명만 같은 층으로 본다(층 높이 9m, 천장 4~6m).
        private const float SameFloorBelow = 1f;
        private const float SameFloorAbove = 7f;
        private const float LampSearchRadius = 1.5f;
        private const float RestoreFlickerSeconds = 0.6f;
        private static readonly int _emissionColorId = Shader.PropertyToID("_EmissionColor");

        // 주기(초) 중 앞쪽 활성 시간 동안만 조명을 끈다. 추격 중에는 끄지 않는다.
        [SerializeField, Min(1f)]
        private float _cycleSeconds = 30f;

        [SerializeField, Min(0f)]
        private float _activeSeconds = 10f;

        // 이 거리 안에서 괴물 등 뒤에 있는 조명은 벽 너머까지 모두 끈다.
        [SerializeField, Min(1f)]
        private float _reach = 10f;

        // 괴물 앞쪽은 이 거리 안의 조명만 끈다. 다가오는 쪽이 먼저 어두워진다.
        [SerializeField, Min(0f)]
        private float _frontReach = 5f;

        // 꺼진 뒤 다시 켜지기까지의 시간.
        [SerializeField, Min(0f)]
        private float _darkSeconds = 60f;

        private enum Phase
        {
            Lit,
            Dark,
            Restoring,
        }

        private sealed class Lamp
        {
            public Light Light;
            public readonly List<Renderer> Glows = new List<Renderer>();
            public readonly List<Color> GlowColors = new List<Color>();

            // 전화부스 발광 부분과 꺼지기 직전의 PropertyBlock.
            public readonly List<Renderer> BoothGlows = new List<Renderer>();
            public readonly List<MaterialPropertyBlock> BoothBlocks =
                new List<MaterialPropertyBlock>();
            public System.Random Random;
            public Phase Phase;
            public float Intensity;
            public float PhaseEndsAt;
            public float NextToggleAt;
            public bool On = true;
        }

        private readonly NetworkVariable<bool> _active = new NetworkVariable<bool>();
        private readonly List<Lamp> _lamps = new List<Lamp>();
        private readonly HashSet<TelephoneBooth> _booths = new HashSet<TelephoneBooth>();
        private MaterialPropertyBlock _block;
        private float _nextBoothSearchAt;
        private MonsterBrain _brain;
        private Transform _map;
        private float _nextMapSearchAt;
        private float _nextScanAt;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _block = new MaterialPropertyBlock();
        }

        public override void OnNetworkDespawn()
        {
            RestoreAll();
        }

        public override void OnDestroy()
        {
            RestoreAll();
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                _active.Value =
                    _brain.State != MonsterState.Chase
                    && !_brain.IsInVent
                    && Time.time % _cycleSeconds < _activeSeconds;
            }

            if (!FindMap())
            {
                return;
            }

            // 부스는 맵이 생긴 뒤 스폰되고, 클라이언트에는 더 늦게 도착할 수 있어 주기적으로 새 부스를 찾는다.
            if (Time.time >= _nextBoothSearchAt)
            {
                _nextBoothSearchAt = Time.time + MapSearchInterval;
                CollectBooths();
            }

            if (_active.Value && Time.time >= _nextScanAt)
            {
                _nextScanAt = Time.time + ScanInterval;
                TurnOffNearbyLamps();
            }

            foreach (var lamp in _lamps)
            {
                Advance(lamp);
            }
        }

        // 맵은 판마다 새로 만들어지고, 클라이언트에서는 괴물이 맵보다 먼저 스폰될 수 있다.
        private bool FindMap()
        {
            if (_map != null)
            {
                return true;
            }

            _lamps.Clear();
            _booths.Clear();
            if (Time.time < _nextMapSearchAt)
            {
                return false;
            }

            _nextMapSearchAt = Time.time + MapSearchInterval;
            var root = GameObject.Find("GeneratedMap");
            if (root == null)
            {
                return false;
            }

            _map = root.transform;
            CollectLamps();
            return true;
        }

        // 부스 조명(간판·실내등·경광등)은 한 자리에 모여 있어 같이 꺼지고 켜진다. 발광 부분은 첫 조명이 맡는다.
        private void CollectBooths()
        {
            foreach (var booth in FindObjectsByType<TelephoneBooth>(FindObjectsSortMode.None))
            {
                if (!_booths.Add(booth))
                {
                    continue;
                }

                Lamp first = null;
                foreach (var light in booth.GetComponentsInChildren<Light>(true))
                {
                    var lamp = new Lamp { Light = light, Random = new System.Random(_lamps.Count) };
                    _lamps.Add(lamp);
                    first ??= lamp;
                }

                if (first == null)
                {
                    continue;
                }

                foreach (var renderer in booth.GetComponentsInChildren<Renderer>(true))
                {
                    var material = renderer.sharedMaterial;
                    if (material != null && material.IsKeywordEnabled("_EMISSION"))
                    {
                        first.BoothGlows.Add(renderer);
                        first.BoothBlocks.Add(null);
                    }
                }
            }
        }

        // 부스 스크립트가 Update에서 칠한 발광을 꺼진 동안 그 뒤에 검게 덮는다.
        private void LateUpdate()
        {
            foreach (var lamp in _lamps)
            {
                if (lamp.On || lamp.Phase == Phase.Lit || lamp.Light == null)
                {
                    continue;
                }

                foreach (var glow in lamp.BoothGlows)
                {
                    if (glow == null)
                    {
                        continue;
                    }

                    glow.GetPropertyBlock(_block);
                    _block.SetColor(_emissionColorId, Color.black);
                    glow.SetPropertyBlock(_block);
                }
            }
        }

        private void CollectLamps()
        {
            int index = 0;
            foreach (var light in _map.GetComponentsInChildren<Light>(true))
            {
                // 엘리베이터는 출발·탈출 지점이라 늘 밝게 둔다(BlackoutMap과 같은 기준).
                if (
                    light.GetComponentInParent<ElevatorEntrySequence>(true) != null
                    || light.GetComponentInParent<ElevatorShaft>(true) != null
                )
                {
                    continue;
                }

                _lamps.Add(new Lamp { Light = light, Random = new System.Random(index++) });
            }

            // 빛나는 형광등 모델은 가장 가까운 조명 하나만 맡는다. 둘이 맡으면 한쪽이 켜질 때 꺼진 쪽 모델도 빛난다.
            foreach (var renderer in _map.GetComponentsInChildren<Renderer>(true))
            {
                if (!IsGlowing(renderer))
                {
                    continue;
                }

                Lamp owner = null;
                float nearest = LampSearchRadius * LampSearchRadius;
                foreach (var lamp in _lamps)
                {
                    Vector3 light = lamp.Light.transform.position;
                    float distance = (renderer.bounds.ClosestPoint(light) - light).sqrMagnitude;
                    if (distance < nearest)
                    {
                        nearest = distance;
                        owner = lamp;
                    }
                }

                if (owner != null)
                {
                    owner.Glows.Add(renderer);
                    owner.GlowColors.Add(renderer.sharedMaterial.GetColor(_emissionColorId));
                }
            }
        }

        private static bool IsGlowing(Renderer renderer)
        {
            var material = renderer.sharedMaterial;
            return material != null
                && material.IsKeywordEnabled("_EMISSION")
                && material.HasProperty(_emissionColorId)
                && material.GetColor(_emissionColorId).maxColorComponent > 0.01f;
        }

        private void TurnOffNearbyLamps()
        {
            Vector3 position = transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            foreach (var lamp in _lamps)
            {
                if (lamp.Light == null || lamp.Phase != Phase.Lit || lamp.Light.intensity <= 0f)
                {
                    continue;
                }

                Vector3 offset = lamp.Light.transform.position - position;
                float reach = Vector3.Dot(offset, forward) >= 0f ? _frontReach : _reach;
                if (
                    offset.y < -SameFloorBelow
                    || offset.y > SameFloorAbove
                    || Vector3.ProjectOnPlane(offset, Vector3.up).sqrMagnitude > reach * reach
                )
                {
                    continue;
                }

                lamp.Intensity = lamp.Light.intensity;
                SetOn(lamp, false);
                lamp.Phase = Phase.Dark;
                lamp.PhaseEndsAt = Time.time + _darkSeconds;
            }
        }

        private void Advance(Lamp lamp)
        {
            if (lamp.Light == null)
            {
                return;
            }

            switch (lamp.Phase)
            {
                case Phase.Dark:
                    if (Time.time >= lamp.PhaseEndsAt)
                    {
                        lamp.Phase = Phase.Restoring;
                        lamp.PhaseEndsAt = Time.time + RestoreFlickerSeconds;
                        lamp.NextToggleAt = Time.time;
                    }

                    break;
                case Phase.Restoring:
                    if (Time.time >= lamp.PhaseEndsAt)
                    {
                        Restore(lamp);
                    }
                    else if (Time.time >= lamp.NextToggleAt)
                    {
                        SetOn(lamp, !lamp.On);
                        lamp.NextToggleAt =
                            Time.time + 0.05f + (float)lamp.Random.NextDouble() * 0.1f;
                    }

                    break;
            }
        }

        private void SetOn(Lamp lamp, bool on)
        {
            lamp.On = on;
            lamp.Light.intensity = on ? lamp.Intensity : 0f;
            for (int i = 0; i < lamp.Glows.Count; i++)
            {
                var glow = lamp.Glows[i];
                if (glow == null)
                {
                    continue;
                }

                glow.GetPropertyBlock(_block);
                _block.SetColor(_emissionColorId, on ? lamp.GlowColors[i] : Color.black);
                glow.SetPropertyBlock(_block);
            }

            // 부스 발광: 끌 때 지금 상태를 저장하고(검게 덮는 건 LateUpdate), 켤 때 그 상태로 돌린다.
            // 매 프레임 칠하지 않는 부분(쉬는 경광등 렌즈)도 원래 색으로 돌아온다.
            for (int i = 0; i < lamp.BoothGlows.Count; i++)
            {
                var glow = lamp.BoothGlows[i];
                if (glow == null)
                {
                    continue;
                }

                if (!on)
                {
                    lamp.BoothBlocks[i] ??= new MaterialPropertyBlock();
                    glow.GetPropertyBlock(lamp.BoothBlocks[i]);
                }
                else if (lamp.BoothBlocks[i] != null)
                {
                    glow.SetPropertyBlock(lamp.BoothBlocks[i]);
                }
            }
        }

        // 다른 기능(정전 맵 등)이 그사이 조명 세기를 바꿨으면 그 값을 덮어쓰지 않는다.
        private void Restore(Lamp lamp)
        {
            bool untouched = lamp.Light.intensity == 0f || lamp.Light.intensity == lamp.Intensity;
            if (untouched)
            {
                SetOn(lamp, true);
            }

            lamp.Phase = Phase.Lit;
        }

        private void RestoreAll()
        {
            foreach (var lamp in _lamps)
            {
                if (lamp.Light != null && lamp.Phase != Phase.Lit)
                {
                    Restore(lamp);
                }
            }
        }
    }
}
