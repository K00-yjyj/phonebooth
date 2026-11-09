using System.Collections;
using System.Collections.Generic;
using FactoryEscape.Escape;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.UI
{
    public sealed class RoundResultPlayerRow : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _name;

        [SerializeField]
        private TMP_Text _outcome;

        [SerializeField]
        private TMP_Text _titles;

        [SerializeField]
        private UnityEngine.UI.LayoutElement _layout;

        [SerializeField]
        private CanvasGroup _stamp;

        [SerializeField]
        private CanvasGroup _titleGroup;

        [SerializeField]
        private AudioSource _impactSound;

        [SerializeField]
        private AudioSource _typingSound;

        private Vector3 _restScale;
        private Quaternion _restRotation;
        private Vector2 _restPosition;

        private const float PressSeconds = 0.07f;
        private const float ReboundSeconds = 0.06f;
        private const float SettleSeconds = 0.08f;
        private const float TitleHoldSeconds = 0.04f;
        private const float CharacterSeconds = 0.012f;
        private const float KeySoundSeconds = 0.032f;

        private void Awake()
        {
            var rect = (RectTransform)_stamp.transform;
            _restScale = rect.localScale;
            _restRotation = rect.localRotation;
            _restPosition = rect.anchoredPosition;
        }

        public void Show(
            RoundPlayerResult result,
            IReadOnlyList<RoundTitle> titles,
            int playerIndex
        )
        {
            _impactSound.Stop();
            _typingSound.Stop();
            _name.text = PlayerNames.FromMember(result.Member);
            _outcome.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                "Frontend",
                EscapeResultScreen.OutcomeEntry(result.Outcome)
            );
            _outcome.color = EscapeResultScreen.OutcomeColor(result.Outcome);
            SetStampPose(PressSeconds + ReboundSeconds + SettleSeconds);

            _titles.text = string.Empty;
            _titles.gameObject.SetActive(false);
            _titles.maxVisibleCharacters = int.MaxValue;
            _titleGroup.alpha = 1f;
            _layout.preferredHeight = 80f;
            foreach (var title in titles)
            {
                foreach (int winner in title.Winners)
                {
                    if (winner != playerIndex)
                    {
                        continue;
                    }

                    _titles.text =
                        "<size=80%><color=#A66A52>*</color></size> "
                        + LocalizationSettings.StringDatabase.GetLocalizedString(
                            "Frontend",
                            title.NameKey
                        )
                        + "\n<size=64%><color=#A49B8D>"
                        + LocalizationSettings.StringDatabase.GetLocalizedString(
                            "Frontend",
                            title.RuleKey
                        )
                        + "</color></size>";
                    _titles.gameObject.SetActive(true);
                    return;
                }
            }
        }

        public void PrepareReveal()
        {
            _stamp.alpha = 0f;
            _titleGroup.alpha = 1f;
            _titles.maxVisibleCharacters = 0;
        }

        public IEnumerator Reveal()
        {
            float time = 0f;
            for (; time < PressSeconds; time += Time.unscaledDeltaTime)
            {
                SetStampPose(time);
                yield return null;
            }

            SetStampPose(PressSeconds);
            _impactSound.Play();
            for (
                ;
                time < PressSeconds + ReboundSeconds + SettleSeconds;
                time += Time.unscaledDeltaTime
            )
            {
                SetStampPose(time);
                yield return null;
            }

            SetStampPose(PressSeconds + ReboundSeconds + SettleSeconds);
            yield return new WaitForSecondsRealtime(TitleHoldSeconds);
            if (_titles.gameObject.activeSelf)
            {
                _titles.ForceMeshUpdate(true, true);
                int count = _titles.textInfo.characterCount;
                float duration = Mathf.Clamp(count * CharacterSeconds, 0.18f, 0.38f);
                float nextKeyAt = 0f;
                for (float typing = 0f; typing < duration; typing += Time.unscaledDeltaTime)
                {
                    int visible = Mathf.FloorToInt(count * typing / duration);
                    if (
                        visible > _titles.maxVisibleCharacters
                        && typing >= nextKeyAt
                        && !char.IsWhiteSpace(_titles.textInfo.characterInfo[visible - 1].character)
                    )
                    {
                        _typingSound.Play();
                        nextKeyAt = typing + KeySoundSeconds;
                    }

                    _titles.maxVisibleCharacters = visible;
                    yield return null;
                }
            }

            _titles.maxVisibleCharacters = int.MaxValue;
            _typingSound.Stop();
        }

        private void SetStampPose(float time)
        {
            var rect = (RectTransform)_stamp.transform;
            rect.localRotation = _restRotation;
            _stamp.alpha = 1f;
            if (time < PressSeconds)
            {
                float press = Mathf.Pow(time / PressSeconds, 3f);
                rect.localScale = Vector3.Scale(
                    _restScale,
                    new Vector3(Mathf.Lerp(2.1f, 1.1f, press), Mathf.Lerp(2.1f, 0.82f, press), 1f)
                );
                rect.anchoredPosition =
                    _restPosition + new Vector2(0f, Mathf.Lerp(24f, -2.5f, press));
                return;
            }

            if (time < PressSeconds + ReboundSeconds)
            {
                float rebound = Mathf.SmoothStep(0f, 1f, (time - PressSeconds) / ReboundSeconds);
                rect.localScale = Vector3.Scale(
                    _restScale,
                    new Vector3(
                        Mathf.Lerp(1.1f, 0.985f, rebound),
                        Mathf.Lerp(0.82f, 1.035f, rebound),
                        1f
                    )
                );
                rect.anchoredPosition =
                    _restPosition + new Vector2(0f, Mathf.Lerp(-2.5f, 0.8f, rebound));
                return;
            }

            float settle = Mathf.SmoothStep(
                0f,
                1f,
                (time - PressSeconds - ReboundSeconds) / SettleSeconds
            );
            rect.localScale = Vector3.Scale(
                _restScale,
                new Vector3(Mathf.Lerp(0.985f, 1f, settle), Mathf.Lerp(1.035f, 1f, settle), 1f)
            );
            rect.anchoredPosition = _restPosition + new Vector2(0f, 0.8f) * (1f - settle);
        }
    }
}
