using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // Read page keys before the EventSystem moves focus to another control.
    [DefaultExecutionOrder(-100)]
    public sealed class LobbyDossier : MonoBehaviour
    {
        [SerializeField]
        private RectTransform _binder;

        [SerializeField]
        private Canvas _canvas;

        [SerializeField]
        private GameObject[] _pages;

        [SerializeField]
        private TMP_Text[] _clauses;

        [SerializeField]
        private TMP_Text _pageNumber;

        [SerializeField]
        private Button _previous;

        [SerializeField]
        private Button _next;

        [SerializeField]
        private Button _start;

        [SerializeField]
        private Button[] _tabs;

        [SerializeField]
        private Material _indexFaces;

        [SerializeField]
        private Texture2D _paper;

        [SerializeField]
        private DossierControls _controls;

        [SerializeField]
        private GameObject _unsaved;

        [SerializeField]
        private Button _save;

        [SerializeField]
        private Button _discard;

        [SerializeField]
        private Button _cancel;
        private CanvasGroup _group;
        private int _page;
        private int _lastGuide = 1;
        private bool _moving;
        private Action _pending;
        private RenderTexture _snapshot;
        private Camera _captureCamera;
        private Button _previousArea;
        private Button _nextArea;
        private Material _indexInstance;
        private Material _paperBackInstance;
        public int CurrentPage => _page;
        public bool IsMoving => _moving;

        private void Awake()
        {
            _group = _binder.GetComponent<CanvasGroup>();
            var binderImage = _binder.Find("Binder").GetComponent<RawImage>();
            binderImage.color = DossierUi.PaperTint;
            _canvas.transform.Find("DossierElevator").GetComponent<RawImage>().color =
                DossierUi.BackdropTint;
            if (_indexFaces != null)
            {
                _indexInstance = new Material(_indexFaces);
                var paperUv = DossierUi.PaperUv;
                _indexInstance.SetVector(
                    "_PaperUvRect",
                    new Vector4(paperUv.x, paperUv.y, paperUv.width, paperUv.height)
                );
                _paper = (Texture2D)_indexInstance.GetTexture("_IncidentPaper");
                binderImage.material = _indexInstance;
                _paperBackInstance = new Material(_indexInstance);
                _paperBackInstance.SetFloat("_PaperOnly", 1);
            }
            // The paper texture already contains these marks.
            foreach (
                string name in new[] { "OldBloodDrops", "OldDraggedBlood", "OldTallyScratches" }
            )
            {
                _pages[0].transform.Find(name).gameObject.SetActive(false);
            }
            foreach (var tab in _tabs)
            {
                HideUnderline(tab);
            }
            HideUnderline(_previous);
            HideUnderline(_next);
            _previousArea = CreatePageTurnArea("PreviousPageArea", .285f, .505f, -1);
            _nextArea = CreatePageTurnArea("NextPageArea", .670f, .910f, 1);
            _previous.onClick.AddListener(() => Navigate(_page - 1));
            _next.onClick.AddListener(() => Navigate(_page + 1));
            _tabs[0].onClick.AddListener(() => Navigate(0));
            _tabs[1].onClick.AddListener(() => Navigate(_lastGuide));
            _tabs[2].onClick.AddListener(() => Navigate(8));
            _tabs[3].onClick.AddListener(() => Navigate(9));
            _save.onClick.AddListener(() => ResolvePending(true));
            _discard.onClick.AddListener(() => ResolvePending(false));
            _cancel.onClick.AddListener(() =>
            {
                _pending = null;
                _unsaved.SetActive(false);
            });
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            ShowPage(0);
        }

        private void Update()
        {
            ReadPageKeys();
        }

        private static void HideUnderline(Button button)
        {
            foreach (string name in new[] { "LogoUnderline", "LogoUnderlineTrack" })
            {
                var line = button.transform.Find("ButtonSurface/" + name);
                if (line != null)
                {
                    line.gameObject.SetActive(false);
                }
            }
        }

        private Button CreatePageTurnArea(string name, float left, float right, int direction)
        {
            var rect = DossierUi.Full(_binder, name);
            rect.anchorMin = new Vector2(left, .092f);
            rect.anchorMax = new Vector2(right, .917f);
            // Paper content stays above the hit area so controls and stamps receive clicks first.
            rect.SetAsFirstSibling();
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                if (CanTurnPage())
                {
                    Navigate(_page + direction);
                }
            });
            return button;
        }

        private bool CanTurnPage() =>
            !_moving
            && !_unsaved.activeInHierarchy
            && !_controls.IsCapturing
            && _canvas.isActiveAndEnabled
            && _group.interactable
            && _group.blocksRaycasts
            && EventSystem.current != null
            && EventSystem.current.gameObject.scene == gameObject.scene;

        private void ReadPageKeys()
        {
            bool previous = Input.GetKeyDown(KeyCode.LeftArrow);
            bool next = Input.GetKeyDown(KeyCode.RightArrow);
            if (previous == next || !CanTurnPage())
            {
                return;
            }
            var selected = EventSystem.current.currentSelectedGameObject;
            if (selected != null)
            {
                var input = selected.GetComponentInParent<TMP_InputField>();
                if (
                    (input != null && input.isFocused)
                    || selected.GetComponentInParent<Slider>() != null
                    || selected.GetComponentInParent<TMP_Dropdown>() != null
                )
                {
                    return;
                }
            }
            EventSystem.current.SetSelectedGameObject(null);
            Navigate(_page + (next ? 1 : -1));
        }

        public void SetContract(string body)
        {
            var paragraphs = body.Replace("\r", "")
                .Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < _clauses.Length; i++)
            {
                _clauses[i].text = i < paragraphs.Length ? paragraphs[i] : "";
                _clauses[i].fontSize = DossierText.Korean ? 40 : 36;
            }
        }

        public void Navigate(int page)
        {
            if (
                _moving
                || _unsaved.activeInHierarchy
                || page == _page
                || page < 0
                || page >= _pages.Length
            )
            {
                return;
            }
            BeforeLeaving(() => StartCoroutine(TurnPage(page)));
        }

        public void BeforeLeaving(Action action)
        {
            if (_moving)
            {
                return;
            }
            if (_page == 8 && _controls.HasChanges)
            {
                _pending = action;
                _unsaved.SetActive(true);
                return;
            }
            _controls.CancelCapture();
            action();
        }

        private void ResolvePending(bool save)
        {
            if (save)
            {
                _controls.Apply();
            }
            else
            {
                _controls.Discard();
            }
            _unsaved.SetActive(false);
            var action = _pending;
            _pending = null;
            action?.Invoke();
        }

        public void Depart(Action startWork)
        {
            BeforeLeaving(() =>
            {
                var sync = FindFirstObjectByType<DossierDepartureSync>();
                if (sync != null)
                {
                    sync.StartForClients();
                }
                StartCoroutine(LowerBinder(startWork));
            });
        }

        public void FollowDeparture()
        {
            StopAllCoroutines();
            foreach (var leaf in _binder.GetComponentsInChildren<DossierPaperLeaf>())
            {
                Destroy(leaf.gameObject);
            }
            foreach (var shadow in _binder.GetComponentsInChildren<DossierPaperShadow>())
            {
                Destroy(shadow.gameObject);
            }
            _unsaved.SetActive(false);
            _controls.CancelCapture();
            StartCoroutine(LowerBinder(() => { }));
        }

        private IEnumerator LowerBinder(Action startWork)
        {
            _moving = true;
            _group.blocksRaycasts = false;
            Vector2 origin = _binder.anchoredPosition;
            Quaternion rotation = _binder.localRotation;
            Vector2 pivot = _binder.pivot;
            _binder.pivot = new Vector2(.5f, .15f);
            Vector2 pivotOffset = Vector2.down * .35f * _binder.rect.height * _binder.localScale.y;
            Vector2 motionOrigin = origin + pivotOffset;
            for (float t = 0; t < 1.05f; t += Time.unscaledDeltaTime)
            {
                float eased = DepartureEase(t / 1.05f);
                float travel = Mathf.Clamp01((eased - .18f) / .82f);
                float rise = Mathf.Min(eased / .18f, 1f);
                _binder.anchoredPosition =
                    motionOrigin
                    + Vector2.up
                        * Mathf.Lerp(.015f * rise, -1.14f, travel)
                        * _binder.rect.height
                        * _binder.localScale.y;
                _binder.localRotation = Quaternion.Euler(
                    Mathf.Lerp(-2f * rise, 34f, travel),
                    -5f * travel,
                    Mathf.Lerp(-.3f * rise, 5f, travel)
                );
                yield return null;
            }
            startWork();
            // If the server rejected the request after a readiness change, restore the dossier.
            yield return new WaitForSecondsRealtime(3f);
            _binder.anchoredPosition = origin;
            _binder.localRotation = rotation;
            _binder.pivot = pivot;
            _group.blocksRaycasts = true;
            _moving = false;
        }

        private IEnumerator TurnPage(int target)
        {
            _moving = true;
            _group.blocksRaycasts = false;
            bool reverse = target < _page;
            int previous = _page;
            if (reverse)
            {
                ShowPage(target);
            }
            CapturePage();
            ShowPage(reverse ? previous : target);
            var shadowRect = DossierUi.Full(_binder, "PaperCurlShadow");
            shadowRect.anchorMin = new Vector2(.285f, .092f);
            shadowRect.anchorMax = new Vector2(.91f, .917f);
            var shadow = shadowRect.gameObject.AddComponent<DossierPaperShadow>();
            var front = CreateLeaf(false, reverse);
            var back = CreateLeaf(true, reverse);
            for (float t = 0; t < 1.4f; t += Time.unscaledDeltaTime)
            {
                float p = t / 1.4f;
                shadow.SetProgress(reverse ? 1 - p : p);
                front.SetProgress(p);
                back.SetProgress(p);
                yield return null;
            }
            Destroy(shadow.gameObject);
            Destroy(front.gameObject);
            Destroy(back.gameObject);
            ShowPage(target);
            _group.blocksRaycasts = true;
            _moving = false;
        }

        private DossierPaperLeaf CreateLeaf(bool back, bool reverse)
        {
            var obj = new GameObject(back ? "PaperBack" : "PaperFront", typeof(RectTransform));
            obj.layer = _binder.gameObject.layer;
            var rect = (RectTransform)obj.transform;
            rect.SetParent(_binder, false);
            rect.anchorMin = new Vector2(.285f, .092f);
            rect.anchorMax = new Vector2(.91f, .917f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var leaf = obj.AddComponent<DossierPaperLeaf>();
            leaf.Configure(_snapshot, _paper, reverse, back);
            if (back)
            {
                leaf.material = _paperBackInstance;
            }
            return leaf;
        }

        private static float DepartureEase(float progress) =>
            DossierUi.Ease(progress, .42f, .04f, .25f, 1);

        private void CapturePage()
        {
            if (_snapshot == null)
            {
                _snapshot = new RenderTexture(2688, 1520, 24) { name = "DossierPageSnapshot" };
                var obj = new GameObject("DossierCaptureCamera");
                _captureCamera = obj.AddComponent<Camera>();
                _captureCamera.enabled = false;
                _captureCamera.orthographic = true;
                _captureCamera.clearFlags = CameraClearFlags.SolidColor;
                _captureCamera.backgroundColor = Color.black;
                _captureCamera.targetTexture = _snapshot;
                _captureCamera.cullingMask = 1 << _canvas.gameObject.layer;
            }
            var previousMode = _canvas.renderMode;
            var previousCamera = _canvas.worldCamera;
            float previousDistance = _canvas.planeDistance;
            try
            {
                _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                _canvas.worldCamera = _captureCamera;
                _canvas.planeDistance = 1;
                Canvas.ForceUpdateCanvases();
                _captureCamera.Render();
            }
            finally
            {
                _canvas.renderMode = previousMode;
                _canvas.worldCamera = previousCamera;
                _canvas.planeDistance = previousDistance;
                Canvas.ForceUpdateCanvases();
            }
        }

        private void ShowPage(int page)
        {
            _page = page;
            if (page >= 1 && page <= 7)
            {
                _lastGuide = page;
            }
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].SetActive(i == page);
                var ko = _pages[i].transform.Find("ko");
                var en = _pages[i].transform.Find("en");
                if (ko != null)
                {
                    ko.gameObject.SetActive(DossierText.Korean);
                }
                if (en != null)
                {
                    en.gameObject.SetActive(!DossierText.Korean);
                }
            }
            _pageNumber.text = $"{page + 1} / {_pages.Length}";
            _previous.gameObject.SetActive(page > 0);
            _next.gameObject.SetActive(page < _pages.Length - 1);
            _previousArea.gameObject.SetActive(page > 0);
            _nextArea.gameObject.SetActive(page < _pages.Length - 1);
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool selected = i switch
                {
                    0 => page == 0,
                    1 => page > 0 && page < 8,
                    2 => page == 8,
                    _ => page >= 9,
                };
                _tabs[i].GetComponent<Image>().color = Color.clear;
                _tabs[i].GetComponentInChildren<TMP_Text>(true).color = selected
                    ? DossierUi.Pale
                    : DossierUi.Ink;
                if (selected && _indexInstance != null)
                {
                    _indexInstance.SetFloat("_ActiveIndex", i);
                }
                var feedback = _tabs[i].GetComponent<FrontendButtonFeedback>();
                if (feedback != null)
                {
                    feedback.SetActiveTab(selected);
                }
            }
        }

        private void OnLocaleChanged(Locale locale) => ShowPage(_page);

        private void OnDestroy()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            if (_indexInstance != null)
            {
                Destroy(_indexInstance);
            }
            if (_paperBackInstance != null)
            {
                Destroy(_paperBackInstance);
            }
            if (_snapshot != null)
            {
                _snapshot.Release();
                Destroy(_snapshot);
            }
            if (_captureCamera != null)
            {
                Destroy(_captureCamera.gameObject);
            }
        }
    }
}
