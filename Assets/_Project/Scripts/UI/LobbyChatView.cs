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
        private const double ReplyTimeout = 5;
        private const double NoticeDuration = 4;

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
        private uint _requestSequence;
        private uint _resolvedThrough;
        private uint _pendingRequest;
        private uint _draftRevision;
        private uint _sentRevision;
        private double _replyDeadline;
        private double _noticeDeadline;
        private string _noticeKey;
        private bool _scrollToLatest;
        private bool _focusInput;

        private void Awake()
        {
            _input.characterLimit = LobbyChat.CharacterLimit;
            _input.onSubmit.AddListener(Submit);
            _input.onValueChanged.AddListener(_ => _draftRevision++);
            _send.onClick.AddListener(() => Submit(_input.text));
            _chat.SendCompleted += OnSendCompleted;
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

        private void OnDestroy()
        {
            if (_chat != null)
            {
                _chat.SendCompleted -= OnSendCompleted;
            }
        }

        private void LateUpdate()
        {
            if (_focusInput && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(_input.gameObject);
                _input.ActivateInputField();
                _focusInput = false;
            }
            var now = Time.unscaledTimeAsDouble;
            var spawned = _chat != null && _chat.IsSpawned;
            if (!spawned)
            {
                _pendingRequest = 0;
                _resolvedThrough = _requestSequence;
            }
            else if (_pendingRequest != 0 && now >= _replyDeadline)
            {
                _pendingRequest = 0;
                _resolvedThrough = _requestSequence;
                ShowNotice("lobbyChatNoReply");
            }
            if (_noticeKey != null && now >= _noticeDeadline)
            {
                _noticeKey = null;
                Refresh();
            }
            _input.interactable = spawned;
            _send.interactable = CanSubmit(_input.text);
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
            if (Input.compositionString.Length > 0 || !CanSubmit(message))
            {
                return;
            }
            // 호스트에서는 전송 결과가 Send 호출 안에서 바로 돌아올 수 있다.
            _pendingRequest = ++_requestSequence;
            _sentRevision = _draftRevision;
            _replyDeadline = Time.unscaledTimeAsDouble + ReplyTimeout;
            if (!_chat.Send(message, _pendingRequest))
            {
                _pendingRequest = 0;
                return;
            }
            _focusInput = true;
        }

        private bool CanSubmit(string message)
        {
            return _chat != null
                && _chat.CanSendNow
                && (_pendingRequest == 0 || _draftRevision != _sentRevision)
                && LobbyChat.IsValidMessage(message.Trim());
        }

        private void OnSendCompleted(uint requestId, LobbyChatSendResult result)
        {
            if (requestId <= _resolvedThrough || requestId > _requestSequence)
            {
                return;
            }
            _resolvedThrough = requestId;
            var latest = requestId == _pendingRequest;
            if (latest)
            {
                _pendingRequest = 0;
            }
            if (result == LobbyChatSendResult.Accepted)
            {
                if (!latest)
                {
                    return;
                }
                if (_draftRevision == _sentRevision)
                {
                    _input.SetTextWithoutNotify("");
                }
                _noticeKey = null;
                _scrollToLatest = true;
                Refresh();
                return;
            }
            ShowNotice(
                result switch
                {
                    LobbyChatSendResult.BlockedExpression => "lobbyChatBlockedExpression",
                    LobbyChatSendResult.TooFast => "lobbyChatTooFast",
                    _ => "lobbyChatSendFailed",
                }
            );
        }

        private void ShowNotice(string key)
        {
            _noticeKey = key;
            _noticeDeadline = Time.unscaledTimeAsDouble + NoticeDuration;
            _scrollToLatest = true;
            Refresh();
        }

        private void OnLocaleChanged(Locale locale)
        {
            Refresh();
        }

        private void Refresh()
        {
            var messages = _chat != null ? _chat.Messages : null;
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
            if (_noticeKey != null)
            {
                if (_text.Length > 0)
                {
                    _text.Append('\n');
                }
                _text
                    .Append("<color=#E3A486>")
                    .Append(Escape(Translate(_noticeKey)))
                    .Append("</color>");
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
