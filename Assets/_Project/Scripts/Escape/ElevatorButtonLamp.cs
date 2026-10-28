using UnityEngine;

namespace FactoryEscape.Escape
{
    // 엘리베이터 버튼의 불빛. 재질의 발광 색을 켜고 끈다.
    // 버튼 요청은 모든 피어에서 같은 순서로 실행되므로(ElevatorSync) 불빛도 각 피어가 그 흐름에 맞춰 직접 바꾼다.
    [RequireComponent(typeof(Renderer))]
    public sealed class ElevatorButtonLamp : MonoBehaviour
    {
        private static readonly int _emissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField]
        private Color _litColor = new Color(1f, 0.45f, 0.1f) * 1.5f;

        private Renderer _renderer;
        private MaterialPropertyBlock _block;

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            _block = new MaterialPropertyBlock();
            SetLit(false);
        }

        public void SetLit(bool lit)
        {
            _block.SetColor(_emissionColorId, lit ? _litColor : Color.black);
            _renderer.SetPropertyBlock(_block);
        }
    }
}
