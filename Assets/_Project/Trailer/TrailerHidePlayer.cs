using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 컷이 켜진 동안 내 캐릭터 모델을 통째로 숨긴다. 내 캐릭터가 컷 화면 안(예: 시작 엘리베이터)에 서 있을 때 붙인다.
    // 1인칭에서도 1인칭 전용 신발은 켜져 있어 컷 카메라에 떠 있는 신발이 보이기 때문이다.
    // 고스트가 모습을 복사하며 몸을 다시 켜기도 하므로 매 프레임 확인한다. 컷이 꺼지면 원래대로 켠다.
    public sealed class TrailerHidePlayer : MonoBehaviour
    {
        private readonly List<Renderer> _hidden = new List<Renderer>();

        private void LateUpdate()
        {
            var network = NetworkManager.Singleton;
            var player = network != null ? network.LocalClient?.PlayerObject : null;
            if (player == null)
            {
                return;
            }

            foreach (var characterRenderer in player.GetComponentsInChildren<Renderer>())
            {
                if (characterRenderer.enabled)
                {
                    characterRenderer.enabled = false;
                    _hidden.Add(characterRenderer);
                }
            }
        }

        private void OnDisable()
        {
            foreach (var characterRenderer in _hidden)
            {
                if (characterRenderer != null)
                {
                    characterRenderer.enabled = true;
                }
            }

            _hidden.Clear();
        }
    }
}
