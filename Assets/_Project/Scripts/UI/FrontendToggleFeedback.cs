using TMPro;
using UnityEngine;

namespace FactoryEscape.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.UI.Toggle))]
    public sealed class FrontendToggleFeedback : MonoBehaviour
    {
        [SerializeField]
        private UnityEngine.UI.Image _background;

        [SerializeField]
        private TMP_Text _label;

        private UnityEngine.UI.Toggle _toggle;

        private void OnEnable()
        {
            _toggle = GetComponent<UnityEngine.UI.Toggle>();
            _toggle.onValueChanged.AddListener(Refresh);
            Refresh(_toggle.isOn);
        }

        private void OnDisable()
        {
            if (_toggle != null)
            {
                _toggle.onValueChanged.RemoveListener(Refresh);
            }
        }

        private void Refresh(bool selected)
        {
            _background.color = selected
                ? new Color(0.28f, 0.23f, 0.14f, 1f)
                : new Color(0.075f, 0.08f, 0.075f, 1f);
            _label.color = selected
                ? new Color(1f, 0.9f, 0.68f, 1f)
                : new Color(0.9f, 0.9f, 0.86f, 1f);
        }
    }
}
