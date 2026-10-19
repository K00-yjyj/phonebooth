using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 계약서 하단 도장 칸 하나. 도장 이미지는 프리팹의 Stamp에 넣는다.
    // 빈 자리도 레이아웃 공간은 차지해서 다른 칸이 움직이지 않는다.
    public sealed class ContractStampSlot : MonoBehaviour
    {
        [SerializeField]
        private GameObject _content;

        [SerializeField]
        private Image _stamp;

        // 도장 그림과 안쪽 글씨를 함께 나타나게 한다.
        [SerializeField]
        private CanvasGroup _stampGroup;

        [SerializeField]
        private TMP_Text _stampText;

        [SerializeField]
        private TMP_Text _label;

        [SerializeField]
        private float _stampDuration = 0.12f;

        [SerializeField]
        private float _stampStartScale = 1.8f;

        // 내 칸이 아직 비어 있을 때 깜빡여서 누르도록 유도하는 테두리.
        [SerializeField]
        private Image _highlight;

        [SerializeField]
        private float _blinkSpeed = 1.5f;

        [SerializeField]
        private Button _button;

        private bool _stamped;

        public event Action Clicked;

        private void Awake()
        {
            _button.onClick.AddListener(() => Clicked?.Invoke());
        }

        private void Update()
        {
            if (!_highlight.gameObject.activeInHierarchy)
            {
                return;
            }

            var color = _highlight.color;
            color.a = Mathf.PingPong(Time.unscaledTime * _blinkSpeed, 1f);
            _highlight.color = color;
        }

        // 내 칸만 누를 수 있다. 남의 칸은 눌러도 반응하지 않는다.
        public void Show(string label, string stampText, bool stamped, bool isLocal)
        {
            _content.SetActive(true);
            _label.text = label;
            _stampText.text = stampText;
            _label.fontStyle = isLocal ? FontStyles.Bold : FontStyles.Normal;
            _button.interactable = isLocal;
            _highlight.gameObject.SetActive(isLocal && !stamped);
            if (stamped == _stamped)
            {
                return;
            }

            _stamped = stamped;
            StopAllCoroutines();
            _stamp.gameObject.SetActive(stamped);
            _stamp.rectTransform.localScale = Vector3.one;
            if (stamped && isActiveAndEnabled)
            {
                StartCoroutine(PlayStamp());
            }
        }

        // 칸 내용만 숨긴다. 다음에 들어온 사람이 도장을 찍으면 모션이 다시 나온다.
        public void Hide()
        {
            StopAllCoroutines();
            _content.SetActive(false);
            _button.interactable = false;
            _stamped = false;
            _stamp.gameObject.SetActive(false);
            _stamp.rectTransform.localScale = Vector3.one;
        }

        // 크게 떠 있던 도장이 빠르게 줄어들며 종이에 내려찍히는 느낌을 준다.
        private IEnumerator PlayStamp()
        {
            var rect = _stamp.rectTransform;
            for (var time = 0f; time < _stampDuration; time += Time.unscaledDeltaTime)
            {
                var progress = time / _stampDuration;
                rect.localScale =
                    Vector3.one * Mathf.Lerp(_stampStartScale, 1f, progress * progress);
                _stampGroup.alpha = progress;
                yield return null;
            }

            rect.localScale = Vector3.one;
            _stampGroup.alpha = 1f;
        }
    }
}
