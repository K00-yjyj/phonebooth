using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.UI
{
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class LocalizedFontBinding : MonoBehaviour
    {
        [SerializeField]
        private LocalizedTmpFont _font = new LocalizedTmpFont
        {
            TableReference = "FrontendFonts",
            TableEntryReference = "UI",
        };

        private TMP_Text _text;
        private Locale _appliedLocale;

        // Keep temporary visibility recoverable across Editor domain reloads.
        [SerializeField, HideInInspector]
        private bool _waitingForFont;

        [SerializeField, HideInInspector]
        private bool _textWasEnabled;

        public void SetFontEntry(string entry)
        {
            _font.TableEntryReference = entry;
        }

        private void OnEnable()
        {
            _text = GetComponent<TMP_Text>();
            RestoreText();
            _font.AssetChanged += ApplyFont;
            Canvas.preWillRenderCanvases += PrepareForRendering;
        }

        private void OnDisable()
        {
            Canvas.preWillRenderCanvases -= PrepareForRendering;
            _font.AssetChanged -= ApplyFont;
            RestoreText();
        }

        private void ApplyFont(TMP_FontAsset font)
        {
            var operation = _font.CurrentLoadingOperationHandle;
            if (
                !operation.IsValid()
                || !operation.IsDone
                || operation.Result != font
                || font == null
            )
            {
                return;
            }

            _text.font = font;
            _appliedLocale = _font.LocaleOverride ?? LocalizationSettings.SelectedLocale;
            RestoreText();
        }

        private void PrepareForRendering()
        {
            var selection = LocalizationSettings.SelectedLocaleAsync;
            var locale = _font.LocaleOverride;
            if (locale == null && selection.IsDone)
            {
                locale = selection.Result;
            }

            if (locale == null && selection.IsDone && !Application.isPlaying)
            {
                RestoreText();
                return;
            }

            var operation = _font.CurrentLoadingOperationHandle;
            if (
                locale != null
                && _appliedLocale == locale
                && operation.IsValid()
                && operation.IsDone
                && operation.Result != null
            )
            {
                if (_text.font != operation.Result)
                {
                    _text.font = operation.Result;
                }

                RestoreText();
                return;
            }

            // Locale notifications can arrive after translated text has already changed.
            if (!_waitingForFont)
            {
                _textWasEnabled = _text.enabled;
                _waitingForFont = true;
            }

            _text.enabled = false;
        }

        private void RestoreText()
        {
            if (_waitingForFont && _text != null)
            {
                _text.enabled = _textWasEnabled;
                _waitingForFont = false;
            }
        }
    }
}
