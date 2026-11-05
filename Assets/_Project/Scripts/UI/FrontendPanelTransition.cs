using System.Collections;
using UnityEngine;

namespace FactoryEscape.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator), typeof(CanvasGroup))]
    public sealed class FrontendPanelTransition : MonoBehaviour
    {
        [SerializeField]
        private float _exitDuration = 0.24f;

        [SerializeField]
        private UnityEngine.UI.Selectable _returnFocus;

        private Animator _animator;
        private CanvasGroup _group;
        private bool _closing;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _group = GetComponent<CanvasGroup>();
            _animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }

        private void OnEnable()
        {
            _closing = false;
            _group.interactable = true;
            _group.blocksRaycasts = true;
            _animator.Play("In", 0, 0f);
        }

        public void Show()
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
                return;
            }

            StopAllCoroutines();
            OnEnable();
        }

        public void Hide()
        {
            if (!_closing && isActiveAndEnabled)
            {
                StartCoroutine(CloseAfterTransition());
            }
        }

        private IEnumerator CloseAfterTransition()
        {
            _closing = true;
            _group.interactable = false;
            // 퇴장 모션 중에도 뒤쪽 메뉴로 클릭이 통과하지 않아야 한다.
            _group.blocksRaycasts = true;
            _animator.Play("Out", 0, 0f);
            yield return new WaitForSecondsRealtime(_exitDuration);
            gameObject.SetActive(false);
            if (_returnFocus != null && _returnFocus.IsActive() && _returnFocus.IsInteractable())
            {
                _returnFocus.Select();
            }
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            _closing = false;
        }
    }
}
