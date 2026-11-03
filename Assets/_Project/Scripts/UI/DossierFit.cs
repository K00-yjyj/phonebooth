using UnityEngine;

namespace FactoryEscape.UI
{
    [ExecuteAlways]
    public sealed class DossierFit : MonoBehaviour
    {
        private void OnEnable() => Fit();

        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            var rect = (RectTransform)transform;
            if (rect.parent is not RectTransform parent)
            {
                return;
            }
            float scale = Mathf.Min(parent.rect.width / 2688f, parent.rect.height / 1520f);
            rect.localScale = Vector3.one * scale;
        }
    }
}
