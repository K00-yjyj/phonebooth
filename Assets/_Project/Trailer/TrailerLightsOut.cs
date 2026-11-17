using System.Collections.Generic;
using FactoryEscape.Escape;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 오피스녀 능력 컷용. 이 오브젝트(TrailerMonster)가 지나간 등 뒤의 맵 조명을 끄고 하이힐 발소리를 낸다.
    // 게임 OfficeGirlLightsOut과 같은 기준(같은 층, Reach 안, 등 뒤, 엘리베이터 제외)으로 끄되,
    // 게임의 30초 주기 대신 컷 내내 켜져 있다. 컷이 꺼지면 조명을 원래 세기로 되돌린다.
    public sealed class TrailerLightsOut : MonoBehaviour
    {
        private const float SameFloorBelow = 1f;
        private const float SameFloorAbove = 7f;
        private const float LampSearchRadius = 1.5f;
        private static readonly int _emissionColorId = Shader.PropertyToID("_EmissionColor");

        // 이 거리 안에서 등 뒤에 있는 조명을 끈다. 게임은 10m다.
        [SerializeField, Min(1f)]
        private float _reach = 10f;

        // 컷이 켜진 뒤 이 시각부터 끈다.
        [SerializeField, Min(0f)]
        private float _startAt = 0.5f;

        // 비우면 발소리를 내지 않는다. 게임 오피스녀 발소리는 OfficeGirl_HeelStep이다.
        [SerializeField]
        private AudioClip _heelStep;

        // 걸은 거리 이만큼마다 한 번 딛는다.
        [SerializeField, Min(0.1f)]
        private float _stepMeters = 0.7f;

        private sealed class Lamp
        {
            public Light Light;
            public float Intensity;
            public bool Off;
            public readonly List<Renderer> Glows = new List<Renderer>();
            public readonly List<Color> GlowColors = new List<Color>();
        }

        private readonly List<Lamp> _lamps = new List<Lamp>();
        private MaterialPropertyBlock _block;
        private AudioSource _source;
        private Vector3 _lastPosition;
        private float _walked;
        private float _enabledAt;

        private void OnEnable()
        {
            _block ??= new MaterialPropertyBlock();
            _enabledAt = Time.time;
            _lastPosition = transform.position;
            _walked = 0f;
            CollectLamps();
            if (_heelStep != null && _source == null)
            {
                _source = gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 1f;
                _source.minDistance = 3f;
                _source.maxDistance = 30f;
                _source.rolloffMode = AudioRolloffMode.Linear;
            }
        }

        private void OnDisable()
        {
            foreach (var lamp in _lamps)
            {
                if (lamp.Light != null && lamp.Off)
                {
                    SetOn(lamp, true);
                }
            }

            _lamps.Clear();
        }

        // TrailerMonster가 Update에서 자리를 옮긴 뒤 등 뒤를 판단한다.
        private void LateUpdate()
        {
            if (Time.time - _enabledAt >= _startAt)
            {
                TurnOffLampsBehind();
            }

            Step();
        }

        private void CollectLamps()
        {
            _lamps.Clear();
            var map = GameObject.Find("GeneratedMap");
            if (map == null)
            {
                Debug.LogWarning("[Trailer] 맵(GeneratedMap)을 찾지 못해 조명을 끄지 않습니다.");
                return;
            }

            foreach (var light in map.GetComponentsInChildren<Light>(true))
            {
                if (
                    light.GetComponentInParent<ElevatorEntrySequence>(true) != null
                    || light.GetComponentInParent<ElevatorShaft>(true) != null
                )
                {
                    continue;
                }

                _lamps.Add(new Lamp { Light = light });
            }

            // 빛나는 형광등 모델은 가장 가까운 조명 하나에 묶어 같이 끈다(게임과 같다).
            foreach (var renderer in map.GetComponentsInChildren<Renderer>(true))
            {
                var material = renderer.sharedMaterial;
                if (
                    material == null
                    || !material.IsKeywordEnabled("_EMISSION")
                    || !material.HasProperty(_emissionColorId)
                    || material.GetColor(_emissionColorId).maxColorComponent <= 0.01f
                )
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
                    owner.GlowColors.Add(material.GetColor(_emissionColorId));
                }
            }
        }

        private void TurnOffLampsBehind()
        {
            Vector3 position = transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            foreach (var lamp in _lamps)
            {
                if (lamp.Off || lamp.Light == null || lamp.Light.intensity <= 0f)
                {
                    continue;
                }

                Vector3 offset = lamp.Light.transform.position - position;
                if (
                    offset.y < -SameFloorBelow
                    || offset.y > SameFloorAbove
                    || Vector3.ProjectOnPlane(offset, Vector3.up).sqrMagnitude > _reach * _reach
                    || Vector3.Dot(offset, forward) >= 0f
                )
                {
                    continue;
                }

                lamp.Intensity = lamp.Light.intensity;
                SetOn(lamp, false);
            }
        }

        private void SetOn(Lamp lamp, bool on)
        {
            lamp.Off = !on;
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
        }

        private void Step()
        {
            Vector3 position = transform.position;
            _walked += Vector3.Distance(position, _lastPosition);
            _lastPosition = position;
            if (_source == null || _walked < _stepMeters)
            {
                return;
            }

            _walked -= _stepMeters;
            _source.pitch = Random.Range(0.95f, 1.05f);
            _source.PlayOneShot(_heelStep);
        }
    }
}
