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

        // 도장이 찍히는 동안 투명도를 함께 바꾼다.
        [SerializeField]
        private CanvasGroup _stampGroup;

        [SerializeField]
        private TMP_Text _label;

        [SerializeField]
        private float _stampDuration = 0.12f;

        [SerializeField]
        private float _stampStartScale = 1.8f;

        // 이전 로컬 도장 테두리는 숨긴다.
        [SerializeField]
        private Image _highlight;

        [SerializeField]
        private Button _button;

        [SerializeField]
        private bool _dossierMotion;

        private bool _stamped;
        private bool _local;
        private float _unreadySince;

        public event Action Clicked;

        private void Awake()
        {
            _button.onClick.AddListener(() => Clicked?.Invoke());
            foreach (string name in new[] { "LogoUnderline", "LogoUnderlineTrack" })
            {
                var line = _button.transform.Find("ButtonSurface/" + name);
                if (line != null)
                {
                    line.gameObject.SetActive(false);
                }
            }
        }

        private void OnEnable()
        {
            if (_stamped)
            {
                // 페이지를 숨기면 도장 코루틴이 중단되므로 완료된 표시로 복원한다.
                _stamp.rectTransform.localScale = Vector3.one;
                _stampGroup.alpha = _dossierMotion ? .92f : 1f;
            }
        }

        private void Update()
        {
            if (_dossierMotion && _local && !_stamped && _content.activeInHierarchy)
            {
                float pulse =
                    .5f
                    - .5f * Mathf.Cos((Time.unscaledTime - _unreadySince) * (2f * Mathf.PI / 1.8f));
                _stampGroup.alpha = Mathf.Lerp(.14f, .62f, pulse);
            }
        }

        // 내 칸만 누를 수 있다. 남의 칸은 눌러도 반응하지 않는다.
        public void Show(string label, bool stamped, bool isLocal)
        {
            _content.SetActive(true);
            _label.text = label;
            _label.fontStyle = isLocal ? FontStyles.Bold : FontStyles.Normal;
            _button.interactable = isLocal;
            _highlight.gameObject.SetActive(false);
            if (isLocal && !stamped && (!_local || _stamped))
            {
                _unreadySince = Time.unscaledTime;
            }
            _local = isLocal;
            if (_dossierMotion)
            {
                _stamp.gameObject.SetActive(stamped || isLocal);
                if (!stamped)
                {
                    _stampGroup.alpha = .18f;
                    _stamp.color = Color.white;
                }
            }
            if (stamped == _stamped)
            {
                return;
            }

            _stamped = stamped;
            StopAllCoroutines();
            _stamp.gameObject.SetActive(stamped || (_dossierMotion && isLocal));
            _stamp.color = Color.white;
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
            _local = false;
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
                float eased = _dossierMotion
                    ? DossierUi.Ease(progress, .2f, .7f, .3f, 1)
                    : progress * progress;
                rect.localScale = Vector3.one * Mathf.Lerp(_stampStartScale, 1f, eased);
                _stampGroup.alpha = _dossierMotion ? Mathf.Lerp(.3f, .92f, eased) : progress;
                yield return null;
            }

            rect.localScale = Vector3.one;
            _stampGroup.alpha = _dossierMotion ? .92f : 1f;
        }
    }
}
