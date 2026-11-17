using System.Text;
using FactoryEscape.Escape;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 외부 관전자 화면 표시(S15P31E107-617). 지금 모드·대상, 짧은 안내, 조작 키, Tab을 누르는 동안 대상 목록을 그린다.
    // 키 이름은 사용자 키 설정에서 읽어 바꾼 키가 안내에도 그대로 보인다.
    [RequireComponent(typeof(SpectatorObserver))]
    public sealed class SpectatorObserverHud : MonoBehaviour
    {
        private const float RefreshSeconds = 0.2f;

        private readonly StringBuilder _builder = new StringBuilder();
        private SpectatorObserver _observer;
        private Canvas _canvas;
        private TMP_Text _title;
        private TMP_Text _notice;
        private TMP_Text _hints;
        private TMP_Text _list;
        private GameObject _listPanel;
        private float _nextRefresh;

        private void Awake()
        {
            _observer = GetComponent<SpectatorObserver>();
            var canvasObject = new GameObject("SpectatorObserverHud", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _title = CreateText(
                "Title",
                new Vector2(0.5f, 1f),
                new Vector2(0f, -40f),
                34,
                TextAlignmentOptions.Top
            );
            _notice = CreateText(
                "Notice",
                new Vector2(0.5f, 0.3f),
                Vector2.zero,
                28,
                TextAlignmentOptions.Center
            );
            _hints = CreateText(
                "Hints",
                new Vector2(0f, 0f),
                new Vector2(40f, 40f),
                22,
                TextAlignmentOptions.BottomLeft
            );
            _hints.rectTransform.pivot = new Vector2(0f, 0f);

            _listPanel = new GameObject("TargetList", typeof(RectTransform), typeof(Image));
            _listPanel.transform.SetParent(_canvas.transform, false);
            var panel = (RectTransform)_listPanel.transform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.6f);
            panel.sizeDelta = new Vector2(720f, 360f);
            _listPanel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            _list = CreateText("Lines", Vector2.zero, Vector2.zero, 28, TextAlignmentOptions.Left);
            _list.transform.SetParent(panel, false);
            var lines = _list.rectTransform;
            lines.anchorMin = Vector2.zero;
            lines.anchorMax = Vector2.one;
            lines.offsetMin = new Vector2(32f, 24f);
            lines.offsetMax = new Vector2(-32f, -24f);
        }

        private TMP_Text CreateText(
            string name,
            Vector2 anchor,
            Vector2 position,
            float size,
            TextAlignmentOptions alignment
        )
        {
            var textObject = new GameObject(name, typeof(RectTransform));
            textObject.transform.SetParent(_canvas.transform, false);
            var text = textObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.alignment = alignment;
            text.color = new Color(0.92f, 0.94f, 0.96f, 1f);
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(1600f, 400f);
            return text;
        }

        private void LateUpdate()
        {
            // ESC 메뉴·설정·결과 화면이 열리면 그 화면을 가리지 않게 숨긴다.
            bool visible =
                !FirstPersonPlayerController.InputBlocked && !EscapeResultScreen.IsShowing;
            if (_canvas.enabled != visible)
            {
                _canvas.enabled = visible;
            }

            _listPanel.SetActive(visible && _observer.ShowsTargetList);
            if (!visible || Time.unscaledTime < _nextRefresh)
            {
                return;
            }

            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            ApplyFont();
            _title.text = Translate("observerTitle") + "  ·  " + ModeName() + TargetName();
            var notice = _observer.Notice;
            _notice.text = notice != null ? Translate(notice) : "";
            _hints.text = BuildHints();
            if (_observer.ShowsTargetList)
            {
                _list.text = BuildList();
            }
        }

        // 언어에 따라 글꼴을 바꾸는 기존 HUD(LocalizedFontBinding)의 글꼴을 그대로 쓴다.
        private void ApplyFont()
        {
            var hud = FindAnyObjectByType<SpectatorHud>(FindObjectsInactive.Include);
            var source = hud != null ? hud.GetComponentInChildren<TMP_Text>(true) : null;
            if (source == null || source.font == _title.font)
            {
                return;
            }

            _title.font = _notice.font = _hints.font = _list.font = source.font;
        }

        private string ModeName()
        {
            return Translate(
                _observer.Mode switch
                {
                    SpectatorObserver.ViewMode.FirstPerson => "observerModeFirstPerson",
                    SpectatorObserver.ViewMode.ThirdPerson => "observerModeThirdPerson",
                    SpectatorObserver.ViewMode.Monster => "observerModeMonster",
                    _ => "observerModeFree",
                }
            );
        }

        private string TargetName()
        {
            if (_observer.Mode == SpectatorObserver.ViewMode.Monster)
            {
                return "  ·  " + Translate("observerMonsterName");
            }

            if (
                _observer.Mode == SpectatorObserver.ViewMode.Free
                || _observer.Target == null
                || !_observer.Target.IsSpawned
            )
            {
                return "";
            }

            return $"  ·  {_observer.TargetSeat + 1}. {PlayerNames.InGame(_observer.Target.OwnerClientId)}";
        }

        private string BuildHints()
        {
            _builder.Clear();
            _builder.Append(Hint(SeatKeyRange(), "observerPlayerSelectAction"));
            AppendHint("observer.view", "observerViewAction");
            AppendHint("observer.monster", "observerMonsterAction");
            AppendHint("observer.freeCamera", "observerFreeCameraAction");
            AppendHint("observer.list", "observerListAction");
            if (_observer.Mode == SpectatorObserver.ViewMode.Free)
            {
                _builder.Append('\n');
                string move =
                    Key(GameControlAction.MoveForward)
                    + "/"
                    + Key(GameControlAction.MoveLeft)
                    + "/"
                    + Key(GameControlAction.MoveBackward)
                    + "/"
                    + Key(GameControlAction.MoveRight);
                _builder.Append(Hint(move, "observerMoveAction"));
                AppendHint("observer.ascend", "observerAscendAction");
                _builder
                    .Append("   ")
                    .Append(Hint(Key(GameControlAction.Crouch), "observerDescendAction"));
                _builder
                    .Append("   ")
                    .Append(Hint(Key(GameControlAction.Sprint), "observerFastAction"));
            }

            return _builder.ToString();
        }

        private void AppendHint(string actionId, string actionEntry)
        {
            _builder
                .Append("   ")
                .Append(Hint(GameSettings.FormatKey(GameSettings.GetKey(actionId)), actionEntry));
        }

        private static string SeatKeyRange()
        {
            var keys = SpectatorObserver.SeatKeys;
            return GameSettings.FormatKey(GameSettings.GetKey(keys[0]))
                + "~"
                + GameSettings.FormatKey(GameSettings.GetKey(keys[keys.Length - 1]));
        }

        private static string Key(GameControlAction action)
        {
            return GameSettings.FormatKey(GameSettings.GetKey(action));
        }

        private static string Hint(string key, string actionEntry)
        {
            return $"[{key}] {Translate(actionEntry)}";
        }

        private string BuildList()
        {
            _builder.Clear();
            for (int seat = 0; seat < SpectatorObserver.SeatKeys.Length; seat++)
            {
                var player = SpectatorObserver.FindPlayerAtSeat(seat, out var state);
                bool current =
                    player != null
                    && player == _observer.Target
                    && _observer.Mode
                        is SpectatorObserver.ViewMode.FirstPerson
                            or SpectatorObserver.ViewMode.ThirdPerson;
                string name = PlayerSpawner.TryGetMemberAtSeat(seat, out var member)
                    ? PlayerNames.FromMember(member)
                    : PlayerNames.FromSeat(seat);
                _builder
                    .Append(current ? "> " : "   ")
                    .Append('[')
                    .Append(
                        GameSettings.FormatKey(
                            GameSettings.GetKey(SpectatorObserver.SeatKeys[seat])
                        )
                    )
                    .Append("] ")
                    .Append(state == SpectatorObserver.SeatState.Empty ? "-" : name)
                    .Append("  ")
                    .Append(Translate(StateEntry(state)))
                    .Append('\n');
            }

            bool monster = HasMonster();
            _builder
                .Append(_observer.Mode == SpectatorObserver.ViewMode.Monster ? "> " : "   ")
                .Append('[')
                .Append(GameSettings.FormatKey(GameSettings.GetKey("observer.monster")))
                .Append("] ")
                .Append(Translate("observerMonsterName"))
                .Append("  ")
                .Append(monster ? "" : Translate("observerNoMonster"));
            return _builder.ToString();
        }

        private static string StateEntry(SpectatorObserver.SeatState state)
        {
            return state switch
            {
                SpectatorObserver.SeatState.Alive => "observerStateAlive",
                SpectatorObserver.SeatState.Dead => "observerStateDead",
                SpectatorObserver.SeatState.Disconnected => "observerStateLeft",
                _ => "observerStateEmpty",
            };
        }

        private static bool HasMonster()
        {
            var network = NetworkManager.Singleton;
            if (network == null || network.SpawnManager == null)
            {
                return false;
            }

            foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
            {
                if (spawned != null && spawned.TryGetComponent(out MonsterVentSync _))
                {
                    return true;
                }
            }

            return false;
        }

        private static string Translate(string key)
        {
            return LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key);
        }
    }
}
