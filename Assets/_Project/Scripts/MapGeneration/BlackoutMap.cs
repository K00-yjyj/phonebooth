using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Escape;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.MapGeneration
{
    // 정전 맵(MapLayout.Blackout)의 GeneratedMap에 TempMapGenerator가 방을 다 놓은 뒤 붙인다.
    // 처음엔 평소처럼 밝다가, 출발 엘리베이터 문이 열리고 잠시 뒤 조명이 몇 번 깜빡이고 한꺼번에 꺼진다.
    // 방 조명은 꺼지고 몇 개만 희미한 붉은 비상등으로 남는다. 엘리베이터는 출발·도착 지점이라 밝은 채로 둔다. 손전등은 플레이어에 달려 있어 그대로 쓴다.
    // 괴물은 손전등 켠 플레이어를 더 멀리서 보므로(MonsterSettings.FlashlightReach) 켤지 말지가 고민거리가 된다.
    // 모든 피어가 같은 시드로 같은 순서의 방을 만들고 문 열림도 각자 받으므로 남는 비상등도 같다. 맵이 사라지면 환경광을 돌린다.
    public sealed class BlackoutMap : MonoBehaviour
    {
        // 조명 이만큼마다 하나를 비상등으로 남긴다. 완전한 암흑이면 길을 못 찾아 손전등을 끌 이유가 없다.
        private const int EmergencyEvery = 6;
        private const float EmergencyIntensityScale = 0.25f;

        // 문이 열리고 바깥을 한 번 둘러볼 만큼 기다렸다가 끈다.
        private const float DelayAfterDoorOpen = 2f;

        // 문 열림을 못 받았을 때(이미 열린 뒤 붙었거나 입장 연출이 없는 경우) 이만큼 지나면 그냥 끈다.
        private const float FallbackSeconds = 30f;

        // 꺼지기 직전 깜빡임. 꺼짐·켜짐 시간(초)을 번갈아 둔다. 마지막은 꺼진 채로 끝난다.
        private static readonly float[] _flicker = { 0.07f, 0.12f, 0.05f, 0.35f, 0.06f, 0.08f };

        private static readonly Color _emergencyColor = new Color(1f, 0.12f, 0.08f);
        private static readonly Color _ambientColor = new Color(0.01f, 0.01f, 0.012f);

        private readonly List<Light> _lights = new List<Light>();
        private readonly List<float> _intensities = new List<float>();
        private RenderSettingsSnapshot _saved;
        private bool _doorOpened;
        private bool _started;

        private void Awake()
        {
            _saved = RenderSettingsSnapshot.Capture();
            foreach (var light in GetComponentsInChildren<Light>(true))
            {
                if (
                    light.GetComponentInParent<ElevatorEntrySequence>(true) == null
                    && light.GetComponentInParent<ElevatorShaft>(true) == null
                )
                {
                    _lights.Add(light);
                    _intensities.Add(light.intensity);
                }
            }

            ElevatorEntrySequence.EntryDoorOpened += OnEntryDoorOpened;
        }

        private void OnDestroy()
        {
            ElevatorEntrySequence.EntryDoorOpened -= OnEntryDoorOpened;
            _saved?.Restore();
        }

        private IEnumerator Start()
        {
            float fallbackAt = Time.time + FallbackSeconds;
            yield return new WaitUntil(() => _doorOpened || Time.time >= fallbackAt);
            if (_doorOpened)
            {
                yield return new WaitForSeconds(DelayAfterDoorOpen);
            }

            for (int i = 0; i < _flicker.Length; i++)
            {
                SetPowered(i % 2 == 1);
                yield return new WaitForSeconds(_flicker[i]);
            }

            CutPower();
        }

        private void OnEntryDoorOpened()
        {
            _doorOpened = true;
        }

        // 깜빡이는 동안은 세기만 바꾼다. enabled는 FloorCulling이 다른 층 조명을 끄고 켜는 데 쓴다.
        private void SetPowered(bool powered)
        {
            for (int i = 0; i < _lights.Count; i++)
            {
                if (_lights[i] != null)
                {
                    _lights[i].intensity = powered ? _intensities[i] : 0f;
                }
            }

            if (powered)
            {
                _saved.Restore();
            }
            else
            {
                Darken();
            }
        }

        private void CutPower()
        {
            Darken();
            for (int i = 0; i < _lights.Count; i++)
            {
                var light = _lights[i];
                if (light == null)
                {
                    continue;
                }

                if (i % EmergencyEvery != 0)
                {
                    // FloorCulling이 다른 층이라 꺼 둔 조명은 나중에 다시 켜므로 세기도 0으로 둔다.
                    light.intensity = 0f;
                    light.enabled = false;
                    continue;
                }

                light.color = _emergencyColor;
                light.intensity = _intensities[i] * EmergencyIntensityScale;
                light.shadows = LightShadows.None;
            }
        }

        private static void Darken()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = _ambientColor;
        }
    }
}
