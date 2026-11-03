using System.Collections;
using UnityEngine;

namespace FactoryEscape.UI
{
    public sealed class FrontendWarning : MonoBehaviour
    {
        [SerializeField]
        private CanvasGroup _panel;

        [SerializeField]
        private CanvasGroup _menu;

        public static bool Acknowledged { get; private set; }
        public static bool Transitioning { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Acknowledged = false;
            Transitioning = false;
        }

        private void Awake()
        {
            if (Acknowledged)
            {
                _panel.gameObject.SetActive(false);
                return;
            }

            _panel.alpha = 1f;
            _menu.interactable = false;
            _menu.blocksRaycasts = false;
            _menu.alpha = 0f;
        }

        private IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(1.75f);
            Transitioning = true;
            for (float elapsed = 0f; elapsed < 0.25f; elapsed += Time.unscaledDeltaTime)
            {
                _panel.alpha = 1f - Mathf.Clamp01(elapsed / 0.25f);
                yield return null;
            }

            Acknowledged = true;
            _menu.alpha = 1f;
            _menu.interactable = true;
            _menu.blocksRaycasts = true;
            _panel.gameObject.SetActive(false);
        }
    }
}
