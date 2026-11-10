using System.Collections.Generic;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using FactoryEscape.Voice;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.SmartFormat.PersistentVariables;

namespace FactoryEscape.UI
{
    [DefaultExecutionOrder(100)]
    public sealed class SpectatorHud : MonoBehaviour
    {
        [SerializeField]
        private GameObject _content;

        [SerializeField]
        private LocalizeStringEvent _title;

        [SerializeField]
        private RectTransform _deadList;

        [SerializeField]
        private TMP_Text _nameTemplate;

        [SerializeField]
        private Color _quietColor = new Color(0.55f, 0.57f, 0.6f, 0.65f);

        [SerializeField]
        private Color _speakingColor = new Color(0.92f, 0.96f, 1f, 1f);

        [SerializeField, Min(0.01f)]
        private float _fadeSeconds = 0.2f;

        private readonly Dictionary<ulong, TMP_Text> _labels = new Dictionary<ulong, TMP_Text>();
        private readonly List<FirstPersonPlayerController> _deadPlayers =
            new List<FirstPersonPlayerController>();
        private readonly HashSet<ulong> _seen = new HashSet<ulong>();
        private readonly List<ulong> _gone = new List<ulong>();
        private FirstPersonPlayerController _player;
        private ProximityVoice _voice;
        private float _nextRosterRefresh;
        private readonly StringVariable _targetName = new StringVariable();
        private string _titleEntry;

        private void Awake()
        {
            _title.StringReference.Add("playerName", _targetName);
            _content.SetActive(false);
            _nameTemplate.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            var network = NetworkManager.Singleton;
            if (_player == null && network != null && network.IsListening)
            {
                var local = network.SpawnManager.GetLocalPlayerObject();
                if (local != null)
                {
                    _player = local.GetComponent<FirstPersonPlayerController>();
                    _voice = network.GetComponent<ProximityVoice>();
                }
            }

            bool visible =
                _player != null
                && _player.IsSpawned
                && _player.IsSpectating
                && !FirstPersonPlayerController.InputBlocked;
            if (!visible)
            {
                _content.SetActive(false);
                _nextRosterRefresh = 0f;
                return;
            }

            RefreshTitle();
            _content.SetActive(true);

            if (Time.unscaledTime >= _nextRosterRefresh)
            {
                _nextRosterRefresh = Time.unscaledTime + 0.2f;
                RefreshRoster(network);
            }

            float fade = 1f - Mathf.Exp(-Time.unscaledDeltaTime / _fadeSeconds);
            foreach (var pair in _labels)
            {
                bool speaking = _voice != null && _voice.IsSpeaking(pair.Key);
                pair.Value.color = speaking
                    ? _speakingColor
                    : Color.Lerp(pair.Value.color, _quietColor, fade);
            }
        }

        private void RefreshTitle()
        {
            var target = _player.SpectatedPlayer;
            string entry = "spectatorTitle";
            if (_player.IsSpectatingMonster)
            {
                entry = "spectatorMonsterTitle";
            }
            else if (target != null)
            {
                entry =
                    TelephoneBooth.BroadcastBy(target.OwnerClientId) != null
                        ? "spectatorBroadcastTitle"
                        : "spectatorPlayerTitle";
                _targetName.Value = PlayerNames.InGame(target.OwnerClientId);
            }

            if (_titleEntry != entry)
            {
                _titleEntry = entry;
                _title.StringReference.TableEntryReference = entry;
                _title.RefreshString();
            }
        }

        private void RefreshRoster(NetworkManager network)
        {
            _deadPlayers.Clear();
            _seen.Clear();
            foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
            {
                if (
                    spawned.IsPlayerObject
                    && spawned.TryGetComponent<FirstPersonPlayerController>(out var player)
                    && player.IsDead
                )
                {
                    _deadPlayers.Add(player);
                }
            }

            _deadPlayers.Sort(CompareSeats);
            float rowHeight = _nameTemplate.rectTransform.rect.height;
            _deadList.SetSizeWithCurrentAnchors(
                RectTransform.Axis.Vertical,
                rowHeight * _deadPlayers.Count
            );
            for (int i = 0; i < _deadPlayers.Count; i++)
            {
                ulong id = _deadPlayers[i].OwnerClientId;
                _seen.Add(id);
                if (!_labels.TryGetValue(id, out var label))
                {
                    label = Instantiate(_nameTemplate, _deadList);
                    label.color = _quietColor;
                    label.gameObject.SetActive(true);
                    _labels.Add(id, label);
                }

                label.text = PlayerNames.InGame(id);
                label.rectTransform.anchoredPosition = new Vector2(0f, -rowHeight * i);
            }

            _gone.Clear();
            foreach (var pair in _labels)
            {
                if (!_seen.Contains(pair.Key))
                {
                    Destroy(pair.Value.gameObject);
                    _gone.Add(pair.Key);
                }
            }

            foreach (var id in _gone)
            {
                _labels.Remove(id);
            }
        }

        private static int CompareSeats(
            FirstPersonPlayerController first,
            FirstPersonPlayerController second
        )
        {
            int firstSeat = PlayerSpawner.TryGetSeat(first.OwnerClientId, out var firstValue)
                ? firstValue
                : int.MaxValue;
            int secondSeat = PlayerSpawner.TryGetSeat(second.OwnerClientId, out var secondValue)
                ? secondValue
                : int.MaxValue;
            return firstSeat.CompareTo(secondSeat);
        }
    }
}
