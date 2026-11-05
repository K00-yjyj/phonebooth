using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    public sealed class LobbyChatView : MonoBehaviour
    {
        [SerializeField]
        private LobbyChat _chat;

        [SerializeField]
        private ScrollRect _scroll;

        [SerializeField]
        private TMP_Text _history;

        [SerializeField]
        private TMP_InputField _input;

        [SerializeField]
        private Button _send;

        private readonly StringBuilder _text = new();
        private bool _scrollToLatest;
        private bool _focusInput;

        private void Awake()
        {
            _input.characterLimit = LobbyChat.CharacterLimit;
            _input.onSubmit.AddListener(Submit);
            _send.onClick.AddListener(() => Submit(_input.text));
        }

        private void OnEnable()
        {
            _chat.Changed += Refresh;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            Refresh();
        }

        private void OnDisable()
        {
            _chat.Changed -= Refresh;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        private void LateUpdate()
        {
            if (_focusInput && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(_input.gameObject);
                _input.ActivateInputField();
                _focusInput = false;
            }
            _input.interactable = _chat.IsSpawned;
            _send.interactable = _chat.IsSpawned && LobbyChat.IsValidMessage(_input.text.Trim());
            if (_scrollToLatest)
            {
                Canvas.ForceUpdateCanvases();
                _scroll.verticalNormalizedPosition = 0;
                _scrollToLatest = false;
            }
        }

        private void Submit(string message)
        {
            // 한글 조합을 확정하는 Enter는 전송으로 처리하지 않는다.
            if (Input.compositionString.Length > 0 || !_chat.Send(message))
            {
                return;
            }
            _input.SetTextWithoutNotify("");
            _scrollToLatest = true;
            _focusInput = true;
        }

        private void OnLocaleChanged(Locale locale)
        {
            Refresh();
        }

        private void Refresh()
        {
            var messages = _chat.Messages;
            if (messages == null)
            {
                return;
            }
            var following = _scroll.verticalNormalizedPosition <= .02f;
            _text.Clear();
            foreach (var message in messages)
            {
                if (_text.Length > 0)
                {
                    _text.Append('\n');
                }
                var name = PlayerNames.FromMember(message.Member);
                if (message.Kind == LobbyChatKind.Message)
                {
                    if (_chat.NetworkManager.LocalClientId == message.Member.ClientId)
                    {
                        name = Translate("lobbyChatYou");
                    }
                    _text.Append("<color=#BC7256>").Append(Escape(name)).Append(":</color> ");
                    _text.Append(Escape(message.Text.ToString()));
                }
                else
                {
                    var key =
                        message.Kind == LobbyChatKind.Joined ? "lobbyChatJoined" : "lobbyChatLeft";
                    _text.Append("<color=#A39B87>");
                    _text.Append(Escape(string.Format(Translate(key), name)));
                    _text.Append("</color>");
                }
            }
            _history.text = _text.ToString();
            _scrollToLatest |= following;
        }

        // 사용자 문장의 '<'를 문자 하나씩 감싸 TMP 태그로 해석되지 않게 한다.
        private static string Escape(string value)
        {
            return value.Replace("<", "<noparse><</noparse>");
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
