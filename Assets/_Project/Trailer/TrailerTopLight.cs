using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 어두운 맵에서 캐릭터가 묻히지 않게 머리 위에서 좁게 내리비추는 조명을 붙인다.
    // 컷이 켜져 있는 동안 내 캐릭터와 이 컷의 고스트 팀원·연출용 괴물을 따라다니고, 아래로만 비춰 벽에 빛이 번지지 않는다.
    public sealed class TrailerTopLight : MonoBehaviour
    {
        [SerializeField]
        private float _height = 2.8f;

        [SerializeField]
        private float _intensity = 6f;

        [SerializeField]
        private float _range = 4f;

        [SerializeField]
        private float _angle = 45f;

        [SerializeField]
        private Color _color = new Color(0.75f, 0.85f, 1f);

        private readonly Dictionary<Transform, Light> _lights = new Dictionary<Transform, Light>();

        // 고스트 모습은 내 플레이어가 스폰된 뒤에 생기므로 매 프레임 새 대상을 확인한다.
        private void LateUpdate()
        {
            var network = NetworkManager.Singleton;
            var player = network != null ? network.LocalClient?.PlayerObject : null;
            if (player != null)
            {
                Attach(player.transform);
            }

            foreach (var ghost in GetComponentsInChildren<TrailerGhost>())
            {
                if (ghost.Visual != null)
                {
                    Attach(ghost.Visual);
                }
            }

            foreach (var figure in GetComponentsInChildren<TrailerFigure>())
            {
                Attach(figure.transform);
            }
        }

        private void OnDisable()
        {
            foreach (var light in _lights.Values)
            {
                if (light != null)
                {
                    Destroy(light.gameObject);
                }
            }

            _lights.Clear();
        }

        private void Attach(Transform target)
        {
            if (_lights.ContainsKey(target))
            {
                return;
            }

            var holder = new GameObject("TrailerTopLight");
            holder.transform.SetParent(target, false);
            holder.transform.localPosition = new Vector3(0f, _height, 0f);
            holder.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = holder.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = _angle;
            light.innerSpotAngle = _angle * 0.45f;
            light.range = _range;
            light.intensity = _intensity;
            light.color = _color;
            light.shadows = LightShadows.None;
            _lights.Add(target, light);
        }
    }
}
