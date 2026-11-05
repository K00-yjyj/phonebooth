using System;
using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 시작화면 방 목록의 한 줄. 방 이름·인원을 보여 주고 참가 버튼을 누르면 세션 ID로 알린다.
    public sealed class RoomListRow : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _nameLabel;

        [SerializeField]
        private TMP_Text _playersLabel;

        [SerializeField]
        private Button _joinButton;

        private string _sessionId;
        private Action<string> _join;

        private void Awake()
        {
            _joinButton.onClick.AddListener(() => _join?.Invoke(_sessionId));
        }

        public void Show(ISessionInfo room, Action<string> join)
        {
            _sessionId = room.Id;
            _join = join;
            _nameLabel.text = room.Name;
            _playersLabel.text = $"{room.MaxPlayers - room.AvailableSlots}/{room.MaxPlayers}";
            gameObject.SetActive(true);
        }
    }
}
