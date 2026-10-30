using System.Collections.Generic;
using FactoryEscape.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.UI
{
    // 관전 카메라에 보이는 생존자만 표시한다. 머리 본을 따라가므로 앉기와 애니메이션에도 맞는다.
    [DefaultExecutionOrder(100)]
    public sealed class PlayerNameTags : MonoBehaviour
    {
        private const float HeadOffset = 0.3f;

        // HUD보다 아래에 그린다.
        private const int SortingOrder = -10;
        private const float FontSize = 22f;

        private readonly Dictionary<ulong, TMP_Text> _labels = new Dictionary<ulong, TMP_Text>();
        private readonly Dictionary<ulong, Transform> _heads = new Dictionary<ulong, Transform>();
        private readonly RaycastHit[] _sightHits = new RaycastHit[32];
        private readonly HashSet<ulong> _seen = new HashSet<ulong>();
        private readonly List<ulong> _gone = new List<ulong>();
        private RectTransform _canvas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateRuntime()
        {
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
            var scaler = canvasObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.SetActive(false);
        }

        private void LateUpdate()
        {
            _seen.Clear();
            var network = NetworkManager.Singleton;
            var local =
                network != null && network.IsListening ? network.LocalClient?.PlayerObject : null;
            var observer = local != null ? local.GetComponent<FirstPersonPlayerController>() : null;
            var camera = observer != null ? observer.SpectatorCamera : null;
            bool visible =
                camera != null
                && camera.isActiveAndEnabled
                && !FirstPersonPlayerController.InputBlocked;
            _canvas.gameObject.SetActive(visible);
            if (visible)
            {
                foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
                {
                    if (
                        spawned.IsPlayerObject
                        && spawned != local
                        && spawned.TryGetComponent<FirstPersonPlayerController>(out var player)
                        && !player.IsDead
                    )
                    {
                        ShowIfVisible(player, local.transform, camera);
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
                _heads.Remove(clientId);
            }
        }

        private void OnDisable()
        {
            if (_canvas != null)
            {
                _canvas.gameObject.SetActive(false);
            }
        }

        private void ShowIfVisible(
            FirstPersonPlayerController player,
            Transform local,
            Camera camera
        )
        {
            ulong clientId = player.OwnerClientId;
            var label = LabelFor(player);
            var bone = _heads[clientId];
            Vector3 face = bone != null ? bone.position : player.FlashlightAimTransform.position;
            Vector3 eye = camera.transform.position;
            Vector3 head = face + Vector3.up * HeadOffset;
            Vector3 viewport = camera.WorldToViewportPoint(head);
            if (
                viewport.z < camera.nearClipPlane
                || viewport.z > camera.farClipPlane
                || viewport.x <= 0f
                || viewport.x >= 1f
                || viewport.y <= 0f
                || viewport.y >= 1f
                || IsBlocked(eye, face, player.transform, local)
            )
            {
                return;
            }

            Vector3 screen = camera.WorldToScreenPoint(head);
            label.text = PlayerNames.InGame(clientId);
            label.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
            label.gameObject.SetActive(true);
            _seen.Add(clientId);
        }

        // 내 카메라에서 상대 얼굴까지 선을 그어 벽·바닥에 막히는지 본다. 나와 상대 자신의 충돌체는 무시한다.
        private bool IsBlocked(Vector3 eye, Vector3 face, Transform target, Transform local)
        {
            int count = Physics.RaycastNonAlloc(
                eye,
                face - eye,
                _sightHits,
                Vector3.Distance(eye, face),
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            if (count == _sightHits.Length)
            {
                return true;
            }

            for (int i = 0; i < count; i++)
            {
                var hit = _sightHits[i];
                if (!hit.transform.IsChildOf(target) && !hit.transform.IsChildOf(local))
                {
                    return true;
                }
            }

            return false;
        }

        private TMP_Text LabelFor(FirstPersonPlayerController player)
        {
            ulong clientId = player.OwnerClientId;
            if (_labels.TryGetValue(clientId, out var label) && label != null)
            {
                return label;
            }

            var labelObject = new GameObject($"NameTag{clientId}", typeof(RectTransform));
            labelObject.transform.SetParent(_canvas, false);
            labelObject.SetActive(false);
            label = labelObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = FontSize;
            label.color = new Color(0.835f, 0.851f, 0.859f, 1f);
            label.richText = false;
            label.alignment = TextAlignmentOptions.Bottom;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Truncate;
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = new Vector2(400f, 40f);
            label.rectTransform.pivot = new Vector2(0.5f, 0f);
            labelObject.AddComponent<LocalizedFontBinding>();
            var animator = player.GetComponentInChildren<Animator>();
            _heads[clientId] =
                animator != null && animator.isHuman
                    ? animator.GetBoneTransform(HumanBodyBones.Head)
                    : null;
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
