using System;
using FactoryEscape.Networking;
using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.UI
{
    // 시작화면 방 목록의 한 줄. 방 이름·인원·비밀번호 여부를 보여 주고 참가 버튼을 누르면 방 정보로 알린다.
    // 외부 관전자(S15P31E107-617): 작업자 JOIN GAME과 관전 SPECTATE 버튼, 작업자·관전자 인원을 따로 보인다.
    // SPECTATE는 JOIN 버튼을 복제해 같은 모양·누름 효과를 쓴다. 정원 확인은 서버(SpectatorAdmission)가 다시 한다.
    public sealed class RoomListRow : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _nameLabel;

        [SerializeField]
        private TMP_Text _playersLabel;

        [SerializeField]
        private GameObject _lockIcon;

        [SerializeField]
        private UnityEngine.UI.Button _joinButton;

        private UnityEngine.UI.Button _spectateButton;
        private ISessionInfo _room;
        private Action<ISessionInfo, SpectatorAdmission.JoinRole> _join;

        private void Awake()
        {
            _spectateButton = Instantiate(_joinButton, _joinButton.transform.parent);
            _spectateButton.name = "SpectateButton";
            _spectateButton.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            _joinButton.onClick.AddListener(() =>
                _join?.Invoke(_room, SpectatorAdmission.JoinRole.Player)
            );
            _spectateButton.onClick.AddListener(() =>
                _join?.Invoke(_room, SpectatorAdmission.JoinRole.Spectator)
            );

            // 버튼 글자는 언어에 따라 이 줄이 직접 쓴다. 원래 "참가" 고정 문구 연결은 끈다.
            foreach (var button in new[] { _joinButton, _spectateButton })
            {
                foreach (var localize in button.GetComponentsInChildren<LocalizeStringEvent>(true))
                {
                    localize.enabled = false;
                }

                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.enableAutoSizing = true;
                label.fontSizeMin = 14f;
                label.fontSizeMax = label.fontSize;
                label.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // 이름 | 잠금 | 인원 두 줄 | JOIN GAME | SPECTATE 순서로 줄을 다시 나눈다.
            Place((RectTransform)_nameLabel.transform, 0.02f, 0.38f);
            Place((RectTransform)_playersLabel.transform, 0.43f, 0.6f);
            Place((RectTransform)_joinButton.transform, 0.61f, 0.79f);
            Place((RectTransform)_spectateButton.transform, 0.8f, 0.98f);
            var lockRect = (RectTransform)_lockIcon.transform;
            lockRect.anchorMin = new Vector2(0.405f, lockRect.anchorMin.y);
            lockRect.anchorMax = new Vector2(0.405f, lockRect.anchorMax.y);
            _playersLabel.enableAutoSizing = true;
            _playersLabel.fontSizeMin = 12f;
            _playersLabel.fontSizeMax = _playersLabel.fontSize;
            _playersLabel.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private static void Place(RectTransform rect, float left, float right)
        {
            rect.anchorMin = new Vector2(left, rect.anchorMin.y);
            rect.anchorMax = new Vector2(right, rect.anchorMax.y);
        }

        public void Show(ISessionInfo room, Action<ISessionInfo, SpectatorAdmission.JoinRole> join)
        {
            _room = room;
            _join = join;
            _nameLabel.text = room.Name;

            // 세션 정원은 작업자 + 관전 자리다. 관전자 수는 방장이 세션 속성으로 알린다.
            int spectatorMax = SpectatorSlot.Capacity;
            int playerMax = Mathf.Max(0, room.MaxPlayers - spectatorMax);
            int spectators = Mathf.Clamp(NetworkSession.SpectatorCount(room), 0, spectatorMax);
            int players = Mathf.Clamp(
                room.MaxPlayers - room.AvailableSlots - spectators,
                0,
                playerMax
            );
            _playersLabel.text =
                string.Format(Translate("roomPlayers"), players, playerMax)
                + "\n"
                + string.Format(Translate("roomSpectators"), spectators, spectatorMax);
            _joinButton.interactable = players < playerMax;
            _spectateButton.interactable = spectators < spectatorMax;
            _joinButton.GetComponentInChildren<TMP_Text>(true).text = Translate("roomJoinGame");
            _spectateButton.GetComponentInChildren<TMP_Text>(true).text = Translate("roomSpectate");
            _lockIcon.SetActive(room.HasPassword);
            gameObject.SetActive(true);
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
