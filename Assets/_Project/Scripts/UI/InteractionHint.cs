using UnityEngine;

namespace FactoryEscape.UI
{
    // IInteractable과 같은 오브젝트에 붙이면 HUD 수정 없이 전용 안내를 지정할 수 있다.
    [DisallowMultipleComponent]
    public sealed class InteractionHint : MonoBehaviour
    {
        [
            SerializeField,
            Tooltip("Frontend 한영 테이블의 Smart String 키. {key}는 실제 상호작용 키로 바뀐다.")
        ]
        private string _entryKey;

        [SerializeField, Tooltip("안내를 붙일 위치. 비어 있으면 감지한 충돌체 중앙을 사용한다.")]
        private Transform _anchor;

        [
            SerializeField,
            Tooltip("켜면 실제 상호작용 키의 대상이 되는, 바라보는 물체에만 안내한다.")
        ]
        private bool _requiresAim;

        public string EntryKey => string.IsNullOrEmpty(_entryKey) ? "hudInteract" : _entryKey;
        public bool HasCustomEntry =>
            !string.IsNullOrWhiteSpace(_entryKey) && _entryKey != "hudInteract";
        public bool RequiresAim => _requiresAim;

        public Vector3 GetWorldPosition(Collider target) =>
            _anchor != null ? _anchor.position : target.bounds.center;

        public void SetEntry(string entryKey)
        {
            _entryKey = entryKey;
        }
    }
}
