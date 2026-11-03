using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    public sealed class FrontendBrandIntro : MonoBehaviour
    {
        [SerializeField]
        private CanvasGroup _actions;

        [SerializeField]
        private CanvasGroup _backdrop;

        [SerializeField]
        private RectTransform _logoFrame;

        [SerializeField]
        private RawImage _intact;

        [SerializeField]
        private RawImage _broken;

        [SerializeField]
        private Image _cut;

        [SerializeField]
        private Button _firstAction;

        [SerializeField]
        private AudioSource _sound;

        [SerializeField]
        private AudioClip _ring;

        [SerializeField]
        private AudioClip _pickup;

        [SerializeField]
        private AudioClip _static;

        [SerializeField]
        private AudioClip _assemblyCreak;

        [SerializeField]
        private AudioClip _assemblyClick;

        [SerializeField]
        private AudioClip _boothAttach;

        [SerializeField]
        private RawImage _booth;

        [SerializeField]
        private Image _screenNoise;

        [SerializeField]
        private CanvasGroup _blackout;

        private const float RingLength = 1.10f;
        private const float PickupAt = RingLength;
        private const float StaticAt = 1.24f;
        private const float StaticEnd = 1.46f;
        private const float RowBreakAt = 1.42f;
        private const float ReleaseDuration = .18f;
        private const float ReleaseStagger = .01f;
        private const float AssembleAt = 1.59f;
        private const float AssembleDuration = .44f;
        private const float AssembleStagger = .018f;
        private const float LockAt = 2.25f;
        private const float SeatDuration = .085f;
        private const float SeatStagger = .016f;
        private const float FinalLockAt = LockAt + 4f * SeatStagger + SeatDuration;
        private const float RevealAt = 2.50f;
        private const float BoothMatchDuration = .40f;
        private const float BoothAttachAt = RevealAt + BoothMatchDuration - .20f;
        private const float MenuRevealAt = RevealAt + BoothMatchDuration;

        // Warning holds for 1.75 seconds, then overlaps this intro during its fade: 5 seconds total.
        private const float Duration = 3.25f;

        // Bottom to top: lower white blocks, red stripe, upper white block.
        private static readonly float[] _rowEdges = { 0f, .2694f, .3757f, .5050f, .6436f, 1f };

        // Projected edges of the existing menu booth at 16:9. Scale by height to follow its camera FOV.
        // Bottom logo row to top: left post, threshold, window rail, red sign, right post.
        private static readonly Vector2[] _boothEdgeStarts =
        {
            new Vector2(.602f, .156f),
            new Vector2(.602f, .156f),
            new Vector2(.610f, .463f),
            new Vector2(.592f, .808f),
            new Vector2(.769f, .819f),
        };
        private static readonly Vector2[] _boothEdgeEnds =
        {
            new Vector2(.602f, .799f),
            new Vector2(.769f, .125f),
            new Vector2(.762f, .449f),
            new Vector2(.776f, .833f),
            new Vector2(.769f, .125f),
        };
        private static readonly float[] _boothEdgeWidths = { 26f, 16f, 18f, 52f, 34f };
        private static readonly Vector2[] _unsettledOffsets =
        {
            new Vector2(-18f, -3f),
            new Vector2(-7f, -15f),
            new Vector2(16f, 10f),
            new Vector2(-18f, 64f),
            new Vector2(19f, -9f),
        };
        private static readonly float[] _unsettledAngles = { -3.5f, 2f, -7f, -11f, 3.5f };
        private static bool _played;
        private Material _material;
        private Material _intactMaterial;
        private Material _boothMaterial;
        private Material _noiseMaterial;
        private static readonly int _glitch = Shader.PropertyToID("_Glitch");
        private static readonly int _signalTime = Shader.PropertyToID("_SignalTime");
        private RawImage[] _rows;
        private Vector2 _finalMin;
        private Vector2 _finalMax;
        private RectTransform _actionsRect;
        private Vector2 _actionsPosition;
        private Canvas _canvas;
        private int _menuSortOrder;

        public static bool IsComplete => _played;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _played = false;
        }

        private void Awake()
        {
            _finalMin = _logoFrame.anchorMin;
            _finalMax = _logoFrame.anchorMax;
            _material = new Material(_broken.material);
            _broken.material = _material;
            CreateLogoRows();
            _intactMaterial = new Material(_intact.material);
            _intact.material = _intactMaterial;
            _boothMaterial = new Material(_booth.material);
            _booth.material = _boothMaterial;
            _noiseMaterial = new Material(_screenNoise.material);
            _screenNoise.material = _noiseMaterial;
            _actionsRect = (RectTransform)_actions.transform;
            _actionsPosition = _actionsRect.anchoredPosition;
            _canvas = GetComponent<Canvas>();
            _menuSortOrder = _canvas.sortingOrder;
            _blackout.alpha = 1f;
            _actions.alpha = 0f;
            _actions.interactable = false;
            _actions.blocksRaycasts = false;
            _backdrop.alpha = 0f;
            _intact.color = Color.clear;
            _broken.color = Color.clear;
            _cut.color = Color.clear;
        }

        private IEnumerator Start()
        {
            while (!FrontendWarning.Transitioning && !FrontendWarning.Acknowledged)
            {
                yield return null;
            }
            if (!_played)
            {
                // Keep the logo black level independent of the gameplay brightness tint.
                _canvas.sortingOrder = 32001;
                int cue = 0;
                PlayCue(_ring, 0f);
                for (float t = 0f; t < Duration; t += Time.unscaledDeltaTime)
                {
                    if (cue == 0 && t >= PickupAt)
                    {
                        PlayCue(_pickup, 0f);
                        cue = 1;
                    }
                    if (cue == 1 && t >= StaticAt)
                    {
                        PlayCue(_static, 0f);
                        cue = 2;
                    }
                    if (cue == 2 && t >= RowBreakAt)
                    {
                        PlayCue(_assemblyCreak, .39f);
                        cue = 3;
                    }
                    if (cue == 3 && t >= AssembleAt)
                    {
                        PlayCue(_assemblyCreak, .95f);
                        cue = 4;
                    }
                    if (cue == 4 && t >= LockAt)
                    {
                        PlayCue(_assemblyCreak, 1.73f);
                        cue = 5;
                    }
                    if (cue == 5 && t >= FinalLockAt)
                    {
                        PlayCue(_assemblyClick, 0f);
                        cue = 6;
                    }
                    if (cue == 6 && t >= BoothAttachAt)
                    {
                        PlayCue(_boothAttach, 0f);
                        cue = 7;
                    }
                    float attack = Mathf.Clamp01((t - StaticAt) / .025f);
                    float decay = 1f - Mathf.SmoothStep(0f, 1f, (t - (StaticEnd - .12f)) / .12f);
                    float pulse = .35f + .65f * Mathf.Abs(Mathf.Sin((t - StaticAt) * 27f));
                    float interference = attack * decay * pulse;
                    float reveal = SmootherStep((t - RevealAt) / .58f);
                    float menu = SmootherStep((t - MenuRevealAt) / (Duration - MenuRevealAt));
                    _logoFrame.anchorMin = t < MenuRevealAt ? new Vector2(.15f, .42f) : _finalMin;
                    _logoFrame.anchorMax = t < MenuRevealAt ? new Vector2(.85f, .62f) : _finalMax;
                    float damage = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.Clamp01((t - (StaticAt + .02f)) / .16f)
                    );
                    _intact.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / .4f) * (1f - damage));
                    _broken.color = new Color(1f, 1f, 1f, t < RowBreakAt ? damage : menu);
                    SetInterference(interference, t);
                    float rowMotion = AnimateLogoRows(t);
                    _actionsRect.anchoredPosition =
                        _actionsPosition
                        + new Vector2(
                            Mathf.Sin(t * 173f) * interference * 12f,
                            Mathf.Sin(t * 97f) * interference * 3f
                        );
                    float cutAlpha = t > StaticAt && t < StaticAt + .20f ? interference : 0f;
                    _cut.color = new Color(.85f, .02f, .025f, cutAlpha);
                    _cut.rectTransform.localScale = new Vector3(
                        Mathf.Clamp01((t - StaticAt) / .06f),
                        1f,
                        1f
                    );
                    _backdrop.alpha = reveal;
                    _blackout.alpha = 1f - reveal;
                    _actions.alpha = menu;
                    float gain = 0f;
                    if (cue == 0)
                    {
                        gain = .8f;
                    }
                    else if (cue == 1)
                    {
                        gain = 1f;
                    }
                    else if (cue == 2)
                    {
                        gain = .65f * interference;
                    }
                    else if (cue == 3)
                    {
                        gain = .85f * rowMotion;
                    }
                    else if (cue == 4 || cue == 5)
                    {
                        gain = .55f * rowMotion;
                    }
                    else if (cue == 6)
                    {
                        gain = .55f * Mathf.Clamp01((FinalLockAt + .18f - t) / .06f);
                    }
                    else if (cue == 7)
                    {
                        gain = .85f;
                    }
                    _sound.volume = GameSettings.Current.EffectsVolume * gain;
                    yield return null;
                }
            }
            _played = true;
            _logoFrame.anchorMin = _finalMin;
            _logoFrame.anchorMax = _finalMax;
            _intact.gameObject.SetActive(false);
            _broken.color = Color.white;
            SetInterference(0f, Duration);
            foreach (RawImage row in _rows)
            {
                row.gameObject.SetActive(false);
            }
            _screenNoise.gameObject.SetActive(false);
            _actionsRect.anchoredPosition = _actionsPosition;
            _sound.Stop();
            _canvas.sortingOrder = _menuSortOrder;
            _blackout.alpha = 0f;
            _cut.gameObject.SetActive(false);
            _backdrop.alpha = 1f;
            _actions.alpha = 1f;
            _actions.interactable = true;
            _actions.blocksRaycasts = true;
            _firstAction.Select();
        }

        private void PlayCue(AudioClip clip, float offset)
        {
            _sound.Stop();
            _sound.clip = clip;
            _sound.time = offset;
            _sound.Play();
        }

        private void CreateLogoRows()
        {
            _rows = new RawImage[_rowEdges.Length - 1];
            Rect crop = _broken.uvRect;
            for (int i = 0; i < _rows.Length; i++)
            {
                float lower = _rowEdges[i];
                float upper = _rowEdges[i + 1];
                var row = new GameObject(
                    "LogoRow_" + i,
                    typeof(RectTransform),
                    typeof(RawImage)
                ).GetComponent<RawImage>();
                // Independent of the header logo so its final placement cannot drag the booth apart.
                row.transform.SetParent(_logoFrame.parent, false);
                row.transform.SetSiblingIndex(_logoFrame.GetSiblingIndex() + 1 + i);
                row.rectTransform.anchorMin = row.rectTransform.anchorMax = new Vector2(.5f, .5f);
                row.texture = _broken.texture;
                row.material = _material;
                row.uvRect = new Rect(
                    crop.x,
                    crop.y + crop.height * lower,
                    crop.width,
                    crop.height * (upper - lower)
                );
                row.raycastTarget = false;
                row.gameObject.SetActive(false);
                _rows[i] = row;
            }
        }

        private float AnimateLogoRows(float time)
        {
            if (time < RowBreakAt)
            {
                return 0f;
            }

            Rect bounds = _broken.rectTransform.rect;
            var stage = (RectTransform)_logoFrame.parent;
            float scale = stage.rect.height / 1080f;
            float match = SmootherStep((time - RevealAt) / BoothMatchDuration);
            float opacity = 1f - SmootherStep((time - (RevealAt + .12f)) / .46f);
            Vector2 centerOffset = new Vector2(-.185f * 1920f, .015f * 1080f) * scale;
            float motion = 0f;
            for (int i = 0; i < _rows.Length; i++)
            {
                RawImage row = _rows[i];
                row.gameObject.SetActive(true);
                int order = i * 3 % _rows.Length;
                float releaseProgress = Mathf.Clamp01(
                    (time - RowBreakAt - order * ReleaseStagger) / ReleaseDuration
                );
                float assembleProgress = Mathf.Clamp01(
                    (time - AssembleAt - order * AssembleStagger) / AssembleDuration
                );
                float seatProgress = Mathf.Clamp01(
                    (time - LockAt - order * SeatStagger) / SeatDuration
                );
                float release = Mathf.SmoothStep(0f, 1f, releaseProgress);
                float assemble = SmootherStep(assembleProgress);
                // Leave the frame suspended out of alignment, then seat the red sign last.
                float seated = SmootherStep(seatProgress);
                // Normalized derivatives of the same easing curves keep friction silent at rest.
                float releaseSpeed = 4f * releaseProgress * (1f - releaseProgress);
                float assembleSpeed = 4f * assembleProgress * (1f - assembleProgress);
                float seatSpeed = 4f * seatProgress * (1f - seatProgress);
                motion = Mathf.Max(motion, releaseSpeed);
                motion = Mathf.Max(motion, assembleSpeed * assembleSpeed);
                motion = Mathf.Max(motion, seatSpeed * seatSpeed);
                float direction = i % 2 == 0 ? -1f : 1f;
                float distance = .055f + order * .012f;
                float middle = (_rowEdges[i] + _rowEdges[i + 1]) * .5f;
                Vector2 origin = stage.InverseTransformPoint(
                    _broken.rectTransform.TransformPoint(
                        new Vector3(bounds.center.x, Mathf.Lerp(bounds.yMin, bounds.yMax, middle))
                    )
                );
                Vector2 released =
                    origin
                    + new Vector2(
                        direction * distance * bounds.width,
                        (middle - .5f) * bounds.height * .45f
                    ) * release;
                Vector2 edgeStart = BoothPoint(_boothEdgeStarts[i], stage.rect, scale);
                Vector2 edgeEnd = BoothPoint(_boothEdgeEnds[i], stage.rect, scale);
                Vector2 edge = edgeEnd - edgeStart;
                Vector2 destination = (edgeStart + edgeEnd) * .5f + centerOffset * (1f - match);
                destination += _unsettledOffsets[i] * (1f - seated) * scale;
                Vector2 sourceSize = new Vector2(
                    bounds.width,
                    bounds.height * (_rowEdges[i + 1] - _rowEdges[i])
                );
                row.rectTransform.anchoredPosition =
                    Vector2.Lerp(released, destination, assemble) - stage.rect.center;
                row.rectTransform.sizeDelta = Vector2.Lerp(
                    sourceSize,
                    new Vector2(edge.magnitude, _boothEdgeWidths[i] * scale),
                    assemble
                );
                row.rectTransform.localRotation = Quaternion.Euler(
                    0f,
                    0f,
                    (
                        Mathf.Atan2(edge.y, edge.x) * Mathf.Rad2Deg
                        + _unsettledAngles[i] * (1f - seated)
                    ) * assemble
                );
                row.color = new Color(1f, 1f, 1f, opacity);
            }
            return motion;
        }

        private static Vector2 BoothPoint(Vector2 viewport, Rect stage, float scale)
        {
            return stage.center
                + new Vector2((viewport.x - .5f) * 1920f, (viewport.y - .5f) * 1080f) * scale;
        }

        private static float SmootherStep(float progress)
        {
            float t = Mathf.Clamp01(progress);
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private void SetInterference(float strength, float time)
        {
            _material.SetFloat(_glitch, strength * .055f);
            _intactMaterial.SetFloat(_glitch, strength * .055f);
            _boothMaterial.SetFloat(_glitch, strength);
            _noiseMaterial.SetFloat(_glitch, strength);
            _material.SetFloat(_signalTime, time);
            _intactMaterial.SetFloat(_signalTime, time);
            _boothMaterial.SetFloat(_signalTime, time);
            _noiseMaterial.SetFloat(_signalTime, time);
        }

        private void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
            }
            if (_intactMaterial != null)
            {
                Destroy(_intactMaterial);
            }
            if (_boothMaterial != null)
            {
                Destroy(_boothMaterial);
            }
            if (_noiseMaterial != null)
            {
                Destroy(_noiseMaterial);
            }
        }
    }
}
