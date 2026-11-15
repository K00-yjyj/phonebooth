using System;
using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace FactoryEscape.UI
{
    // 시작화면 방 목록의 한 줄. 방 이름·인원·비밀번호 여부를 보여 주고 참가 버튼을 누르면 방 정보로 알린다.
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

        private ISessionInfo _room;
        private Action<ISessionInfo> _join;

        private void Awake()
        {
            _joinButton.onClick.AddListener(() => _join?.Invoke(_room));
        }

        public void Show(ISessionInfo room, Action<ISessionInfo> join)
        {
            _room = room;
            _join = join;
            _nameLabel.text = room.Name;
            _playersLabel.text = $"{room.MaxPlayers - room.AvailableSlots}/{room.MaxPlayers}";
            _lockIcon.SetActive(room.HasPassword);
            gameObject.SetActive(true);
        }
    }
}
