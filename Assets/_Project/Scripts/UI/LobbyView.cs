using System;
using System.Collections.Generic;
using FactoryEscape.Networking;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 로비 화면. 왼쪽은 참가 코드·닉네임·음성 볼륨, 오른쪽은 계약서와 인원수만큼의 도장 칸이다.
    public sealed class LobbyView : MonoBehaviour
    {
        [SerializeField]
        private LobbyRoster _roster;

        [Header("Players")]
        [SerializeField]
        private TMP_Text _joinCode;

        [SerializeField]
        private Button _copyButton;

        [SerializeField]
        private TMP_Text _playerCount;

        [SerializeField]
        private Transform _playerList;

        [SerializeField]
        private LobbyPlayerRow _playerRowPrefab;

        [SerializeField]
        private Button _leaveButton;

        [Header("Contract")]
        [SerializeField]
        private TMP_Text _title;

        [SerializeField]
        private TMP_Text _body;

        // 왼쪽부터 참가자 목록 순서대로 쓴다. 칸 수가 최대 인원이다.
        [SerializeField]
        private ContractStampSlot[] _stampSlots;

        [SerializeField]
        private Button _startButton;

        private readonly List<LobbyPlayerRow> _rows = new List<LobbyPlayerRow>();

        private void Start()
        {
            // 게임 씬에서 잠근 커서가 남아 있어도 로비 버튼을 누를 수 있게 푼다.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _roster.Changed += Refresh;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            _copyButton.onClick.AddListener(CopyJoinCode);
            _leaveButton.onClick.AddListener(Leave);
            for (var i = 0; i < _stampSlots.Length; i++)
            {
                var index = i;
                _stampSlots[i].Clicked += () => OnStampSlotClicked(index);
            }

            _startButton.onClick.AddListener(() => _roster.StartWorkRpc());
            Refresh();
        }

        private void OnDestroy()
        {
            if (_roster != null)
            {
                _roster.Changed -= Refresh;
            }

            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        private void OnLocaleChanged(Locale locale)
        {
            Refresh();
        }

        // 나가는 동안 다시 누르지 못하게 막고, 실패해도 LeaveGame이 시작화면으로 보낸다.
        private async void Leave()
        {
            _leaveButton.interactable = false;
            try
            {
                await NetworkSession.LeaveGame();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void CopyJoinCode()
        {
            GUIUtility.systemCopyBuffer = NetworkSession.JoinCode;
        }

        // 서버도 보낸 사람 자신의 서명만 바꾸지만, 화면에서도 내 칸이 아니면 무시한다.
        private void OnStampSlotClicked(int seat)
        {
            if (
                !_roster.IsSpawned
                || !TryGetMemberAtSeat(seat, out var member)
                || member.ClientId != NetworkManager.Singleton.LocalClientId
            )
            {
                return;
            }

            _roster.SetSignedRpc(!member.Signed);
        }

        private void Refresh()
        {
            var localClientId = NetworkManager.Singleton.LocalClientId;

            _joinCode.text = string.Format(Translate("contractJoinCode"), NetworkSession.JoinCode);
            _copyButton.GetComponentInChildren<TMP_Text>().text = Translate("contractCopy");
            _leaveButton.GetComponentInChildren<TMP_Text>().text = Translate("lobbyLeave");
            _playerCount.text = string.Format(
                Translate("contractPlayers"),
                _roster.Members.Count,
                NetworkSession.MaxPlayers
            );

            _title.text = Translate("contractTitle");
            _body.text = string.Format(Translate("contractBody"), _roster.RepairTarget);

            // 칸과 왼쪽 목록 모두 서버가 정한 자리 순서로 그려서 모든 화면에서 같은 자리에 보인다.
            var rowCount = 0;
            for (var seat = 0; seat < _stampSlots.Length; seat++)
            {
                if (!TryGetMemberAtSeat(seat, out var member))
                {
                    _stampSlots[seat].Hide();
                    continue;
                }

                var name = DescribePlayer(member);
                var isLocal = member.ClientId == localClientId;
                _stampSlots[seat].Show(name, member.Signed, _roster.IsSpawned && isLocal);
                ShowPlayerRow(rowCount++, member, name, isLocal);
            }

            for (var i = rowCount; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(false);
            }

            var spawned = _roster.IsSpawned;

            // 기획서: 전원 서명해야 방장의 작업 시작 버튼이 켜진다.
            // 방장이 아니어도 버튼은 보여서 무엇을 기다리는지 알 수 있다. 누를 수 있는 건 방장뿐이다.
            _startButton.gameObject.SetActive(spawned);
            _startButton.interactable = _roster.IsServer && _roster.AllSigned;
            _startButton.GetComponentInChildren<TMP_Text>().text = Translate("contractStart");
        }

        private void ShowPlayerRow(int index, LobbyMember member, string name, bool isLocal)
        {
            if (index == _rows.Count)
            {
                var row = Instantiate(_playerRowPrefab, _playerList);
                row.NicknameSubmitted += SetNickname;
                _rows.Add(row);
            }

            _rows[index].gameObject.SetActive(true);
            _rows[index].Show(member.ClientId, name, isLocal);
        }

        private void SetNickname(string nickname)
        {
            if (_roster.IsSpawned)
            {
                _roster.SetNicknameRpc(new FixedString64Bytes(nickname));
            }
        }

        private bool TryGetMemberAtSeat(int seat, out LobbyMember member)
        {
            foreach (var candidate in _roster.Members)
            {
                if (candidate.Seat == seat)
                {
                    member = candidate;
                    return true;
                }
            }

            member = default;
            return false;
        }

        // 닉네임이 없으면 서버가 정한 자리 번호로 표시한다.
        private static string DescribePlayer(LobbyMember member)
        {
            return PlayerNames.FromMember(member);
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
