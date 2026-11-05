using System.Collections;
using TMPro;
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
        private TMP_Text _menuLogo;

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
        private Image _screenNoise;

        [SerializeField]
        private CanvasGroup _blackout;

        private const float PickupAt = 1.10f;
        private const float StaticAt = 1.24f;
        private const float StaticEnd = StaticAt + 1.2f;
        private const float LogoFadeAt = StaticEnd;
        private const float LogoFadeDuration = .22f;
        private const float RevealAt = 2.50f;
        private const float MenuRevealAt = LogoFadeAt + LogoFadeDuration;

        // The warning overlaps this intro during its fade: six seconds to the menu.
        private const float Duration = 3f;

        private static bool _played;
        private Material _material;
        private Material _intactMaterial;
        private Material _noiseMaterial;
        private static readonly int _glitch = Shader.PropertyToID("_Glitch");
        private static readonly int _signalTime = Shader.PropertyToID("_SignalTime");
        private Vector2 _finalMin;
        private Vector2 _finalMax;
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
            _intactMaterial = new Material(_intact.material);
            _intact.material = _intactMaterial;
            _noiseMaterial = new Material(_screenNoise.material);
            _screenNoise.material = _noiseMaterial;
            _canvas = GetComponent<Canvas>();
            _menuSortOrder = _canvas.sortingOrder;
            _sound.volume = 0f;
            _blackout.alpha = 1f;
            _actions.alpha = 0f;
            _actions.interactable = false;
            _actions.blocksRaycasts = false;
            _backdrop.alpha = 0f;
            _intact.color = Color.clear;
            _broken.color = Color.clear;
            _menuLogo.alpha = 0f;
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
                        PlayCue(_pickup, t - PickupAt);
                        cue = 1;
                    }
                    if (cue == 1 && t >= StaticAt)
                    {
                        PlayCue(_static, t - StaticAt);
                        cue = 2;
                    }
                    if (cue == 2 && t >= StaticEnd)
                    {
                        _sound.Stop();
                        cue = 3;
                    }
                    float attack = Mathf.Clamp01((t - StaticAt) / .025f);
                    float decay = 1f - Mathf.SmoothStep(0f, 1f, (t - (StaticEnd - .12f)) / .12f);
                    float pulse = .35f + .65f * Mathf.Abs(Mathf.Sin((t - StaticAt) * 27f));
                    float interference = attack * decay * pulse;
                    float reveal = SmootherStep((t - RevealAt) / (Duration - RevealAt));
                    float menu = SmootherStep((t - MenuRevealAt) / (Duration - MenuRevealAt));
                    float logo = 1f - SmootherStep((t - LogoFadeAt) / LogoFadeDuration);
                    _logoFrame.anchorMin = t < MenuRevealAt ? new Vector2(.15f, .42f) : _finalMin;
                    _logoFrame.anchorMax = t < MenuRevealAt ? new Vector2(.85f, .62f) : _finalMax;
                    float damage = Mathf.SmoothStep(
                        0f,
                        1f,
                        Mathf.Clamp01((t - (StaticAt + .02f)) / .16f)
                    );
                    _intact.color = new Color(
                        1f,
                        1f,
                        1f,
                        SmootherStep(t / .4f) * (1f - damage) * logo
                    );
                    _broken.color = new Color(1f, 1f, 1f, damage * logo);
                    _menuLogo.alpha = menu;
                    SetInterference(interference, t);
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
                    float cueEnd = Duration;
                    if (cue == 0)
                    {
                        gain = .8f;
                        cueEnd = PickupAt;
                    }
                    else if (cue == 1)
                    {
                        gain = 1f;
                        cueEnd = StaticAt;
                    }
                    else if (cue == 2)
                    {
                        gain = .65f * interference;
                        cueEnd = StaticEnd;
                    }
                    float fade = Mathf.SmoothStep(0f, 1f, (cueEnd - t) / .018f);
                    _sound.volume = GameSettings.Current.EffectsVolume * gain * fade;
                    yield return null;
                }
            }
            _played = true;
            _logoFrame.anchorMin = _finalMin;
            _logoFrame.anchorMax = _finalMax;
            _intact.gameObject.SetActive(false);
            _broken.gameObject.SetActive(false);
            _menuLogo.alpha = 1f;
            SetInterference(0f, Duration);
            _screenNoise.gameObject.SetActive(false);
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
            _sound.time = Mathf.Clamp(offset, 0f, clip.length - 1f / clip.frequency);
            _sound.Play();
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
            _noiseMaterial.SetFloat(_glitch, strength);
            _material.SetFloat(_signalTime, time);
            _intactMaterial.SetFloat(_signalTime, time);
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
            if (_noiseMaterial != null)
            {
                Destroy(_noiseMaterial);
            }
        }
    }
}
