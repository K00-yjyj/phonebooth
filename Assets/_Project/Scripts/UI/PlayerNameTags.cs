using System.Collections.Generic;
using FactoryEscape.Voice;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.UI
{
    // 게임 중 다른 플레이어 머리 위에 이름(PlayerNames)을 띄운다. 근거리 음성이 들리는 거리 안에서,
    // 내 카메라에서 그 사람 머리가 벽에 가리지 않을 때만 보인다. 사망자의 이름표는 띄우지 않고, 내가 죽으면 이름표를 모두 숨긴다.
    // 플레이어 프리팹을 건드리지 않도록 실행 시 화면 위 캔버스를 직접 만들고 머리 위치를 화면 좌표로 옮겨 그린다.
    public sealed class PlayerNameTags : MonoBehaviour
    {
        // 근거리 음성(ProximityVoiceOutput)이 들리는 거리와 맞춘다.
        private const float VisibleDistance = 25f;

        // 이 거리부터 서서히 흐려져 VisibleDistance에서 사라진다.
        private const float FadeStartDistance = 20f;

        // 플레이어 오브젝트는 발밑 기준이다. 이름은 머리 위에 두고, 가림 검사는 얼굴 높이로 한다.
        private const float LabelHeight = 2.1f;
        private const float SightHeight = 1.6f;

        // HUD보다 아래에 그린다.
        private const int SortingOrder = -10;
        private const float FontSize = 28f;

        private readonly Dictionary<ulong, TMP_Text> _labels = new Dictionary<ulong, TMP_Text>();
        private readonly HashSet<ulong> _seen = new HashSet<ulong>();
        private readonly List<ulong> _gone = new List<ulong>();
        private RectTransform _canvas;

        // 시연에서는 이름표를 쓰지 않는다. 다시 켜려면 true로 바꾼다.
        private static readonly bool _enabled = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateRuntime()
        {
            if (!_enabled)
            {
                return;
            }

            var root = new GameObject("PlayerNameTags");
            DontDestroyOnLoad(root);
            root.AddComponent<PlayerNameTags>();
        }

        private void Awake()
        {
            var canvasObject = new GameObject(
                "NameTagCanvas",
                typeof(RectTransform),
                typeof(Canvas)
            );
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            _canvas = (RectTransform)canvasObject.transform;
        }

        private void LateUpdate()
        {
            _seen.Clear();
            var network = NetworkManager.Singleton;
            var local =
                network != null && network.IsListening ? network.LocalClient?.PlayerObject : null;
            var camera = local != null ? local.GetComponentInChildren<Camera>() : null;
            var channels = VoiceChannelState.Instance;
            bool localDead =
                channels != null && local != null && channels.IsDead(local.OwnerClientId);
            if (!localDead && camera != null && camera.isActiveAndEnabled)
            {
                foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
                {
                    if (spawned.IsPlayerObject && spawned != local)
                    {
                        ShowIfVisible(spawned, local.transform, camera);
                    }
                }
            }

            // 이번 프레임에 보이지 않은 사람의 이름표는 숨기고, 나간 사람 것은 지운다.
            _gone.Clear();
            foreach (var pair in _labels)
            {
                if (_seen.Contains(pair.Key))
                {
                    continue;
                }

                if (pair.Value == null || !IsSpawnedPlayer(network, pair.Key))
                {
                    _gone.Add(pair.Key);
                }
                else
                {
                    pair.Value.gameObject.SetActive(false);
                }
            }

            foreach (var clientId in _gone)
            {
                if (_labels[clientId] != null)
                {
                    Destroy(_labels[clientId].gameObject);
                }

                _labels.Remove(clientId);
            }
        }

        private void ShowIfVisible(NetworkObject player, Transform local, Camera camera)
        {
            ulong clientId = player.OwnerClientId;
            var channels = VoiceChannelState.Instance;
            if (channels != null && channels.IsDead(clientId))
            {
                return;
            }

            Vector3 eye = camera.transform.position;
            Vector3 head = player.transform.position + Vector3.up * LabelHeight;
            float distance = Vector3.Distance(eye, head);
            if (distance > VisibleDistance)
            {
                return;
            }

            Vector3 screen = camera.WorldToScreenPoint(head);
            if (screen.z <= 0f || IsBlocked(eye, player.transform, local))
            {
                return;
            }

            var label = LabelFor(clientId);
            label.text = PlayerNames.InGame(clientId);
            label.alpha = 1f - Mathf.InverseLerp(FadeStartDistance, VisibleDistance, distance);
            label.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
            label.gameObject.SetActive(true);
            _seen.Add(clientId);
        }

        // 내 카메라에서 상대 얼굴까지 선을 그어 벽·바닥에 막히는지 본다. 나와 상대 자신의 충돌체는 무시한다.
        private static bool IsBlocked(Vector3 eye, Transform target, Transform local)
        {
            Vector3 face = target.position + Vector3.up * SightHeight;
            var hits = Physics.RaycastAll(
                eye,
                face - eye,
                Vector3.Distance(eye, face),
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            foreach (var hit in hits)
            {
                if (!hit.transform.IsChildOf(target) && !hit.transform.IsChildOf(local))
                {
                    return true;
                }
            }

            return false;
        }

        private TMP_Text LabelFor(ulong clientId)
        {
            if (_labels.TryGetValue(clientId, out var label) && label != null)
            {
                return label;
            }

            var labelObject = new GameObject($"NameTag{clientId}", typeof(RectTransform));
            labelObject.transform.SetParent(_canvas, false);
            label = labelObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = FontSize;
            label.alignment = TextAlignmentOptions.Bottom;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = new Vector2(400f, 40f);
            label.rectTransform.pivot = new Vector2(0.5f, 0f);
            labelObject.AddComponent<LocalizedFontBinding>();
            _labels[clientId] = label;
            return label;
        }

        private static bool IsSpawnedPlayer(NetworkManager network, ulong clientId)
        {
            if (network == null || !network.IsListening)
            {
                return false;
            }

            foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
            {
                if (spawned.IsPlayerObject && spawned.OwnerClientId == clientId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
