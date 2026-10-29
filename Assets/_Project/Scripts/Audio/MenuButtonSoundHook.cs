using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FactoryEscape.Audio
{
    // 메뉴 버튼 하나에 붙어 마우스를 올리거나 누를 때 MenuButtonSounds에 알린다. MenuButtonSounds가 실행 중에 붙인다.
    // 클릭(뗄 때)이 아니라 누르는 순간 소리를 내야 손과 소리가 맞는다. 누를 수 없는 버튼(예: 서명 전 작업 시작)은 조용하다.
    [RequireComponent(typeof(Selectable))]
    public sealed class MenuButtonSoundHook
        : MonoBehaviour,
            IPointerEnterHandler,
            IPointerDownHandler
    {
        private Selectable _selectable;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_selectable.IsInteractable())
            {
                MenuButtonSounds.PlayHover();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (
                _selectable.IsInteractable()
                && eventData.button == PointerEventData.InputButton.Left
            )
            {
                MenuButtonSounds.PlayClick();
            }
        }
    }
}
