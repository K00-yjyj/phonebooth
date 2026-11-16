using TMPro;
using UnityEngine;

namespace FactoryEscape.UI
{
    // TMP_InputField appends an invisible character for caret tracking. Center the visible
    // glyphs even when that character affects TMP's horizontal or vertical bounds.
    public sealed class CenteredInputText : TextMeshProUGUI
    {
        protected override void OnEnable()
        {
            base.OnEnable();
            OnPreRenderText += CenterVisibleGlyphs;
        }

        protected override void OnDisable()
        {
            OnPreRenderText -= CenterVisibleGlyphs;
            base.OnDisable();
        }

        private void CenterVisibleGlyphs(TMP_TextInfo info)
        {
            Vector2 min = Vector2.positiveInfinity;
            Vector2 max = Vector2.negativeInfinity;
            for (int i = 0; i < info.characterCount; i++)
            {
                ref TMP_CharacterInfo glyph = ref info.characterInfo[i];
                if (glyph.isVisible && glyph.character != '\u200b')
                {
                    min = Vector2.Min(min, glyph.bottomLeft);
                    max = Vector2.Max(max, glyph.topRight);
                }
            }

            if (float.IsInfinity(min.x))
            {
                return;
            }

            Rect rect = rectTransform.rect;
            Vector2 delta = rect.center - (min + max) * 0.5f;
            if (max.x - min.x > rect.width)
            {
                // Allow the input field to scroll over a line wider than the viewport.
                delta.x = 0f;
            }

            Vector3 offset = delta;
            for (int i = 0; i < info.characterCount; i++)
            {
                ref TMP_CharacterInfo glyph = ref info.characterInfo[i];
                glyph.origin += delta.x;
                glyph.xAdvance += delta.x;
                glyph.ascender += delta.y;
                glyph.baseLine += delta.y;
                glyph.descender += delta.y;
                glyph.bottomLeft += offset;
                glyph.topLeft += offset;
                glyph.topRight += offset;
                glyph.bottomRight += offset;
                if (glyph.isVisible)
                {
                    Vector3[] vertices = info.meshInfo[glyph.materialReferenceIndex].vertices;
                    for (int vertex = glyph.vertexIndex; vertex < glyph.vertexIndex + 4; vertex++)
                    {
                        vertices[vertex] += offset;
                    }
                }
            }
        }
    }
}
