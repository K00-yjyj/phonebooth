using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 괴물이 층을 옮길 때 드나드는 환풍구. 환풍구 앞 걸을 수 있는 바닥 위치에 놓는다.
    // 괴물이 드나들면 금속 긁힘 소리와 덮개 흔들림으로 위치를 짐작하게 한다. 소리와 덮개는 에셋이 생기면 연결한다.
    public sealed class MonsterVent : MonoBehaviour
    {
        private static readonly List<MonsterVent> _active = new List<MonsterVent>();

        [SerializeField]
        private AudioSource _scrapeSound;

        [SerializeField]
        private Transform _cover;

        [SerializeField]
        private float _shakeDuration = 1.5f;

        [SerializeField]
        private float _shakeAngle = 6f;

        private Quaternion _coverRestRotation;
        private float _shakeTimeLeft;

        public static IReadOnlyList<MonsterVent> Active => _active;

        public Vector3 Position => transform.position;

        public bool IsShaking => _shakeTimeLeft > 0f;

        private void Awake()
        {
            if (_cover != null)
            {
                _coverRestRotation = _cover.localRotation;
            }
        }

        private void OnEnable()
        {
            _active.Add(this);
        }

        private void OnDisable()
        {
            _active.Remove(this);
        }

        public void PlayMonsterPassing()
        {
            if (_scrapeSound != null)
            {
                _scrapeSound.Play();
            }

            _shakeTimeLeft = _shakeDuration;
        }

        private void Update()
        {
            if (_shakeTimeLeft <= 0f || _cover == null)
            {
                return;
            }

            _shakeTimeLeft -= Time.deltaTime;
            if (_shakeTimeLeft <= 0f)
            {
                _cover.localRotation = _coverRestRotation;
                return;
            }

            // 끝날수록 약하게 흔들린다.
            float angle = _shakeAngle * (_shakeTimeLeft / _shakeDuration);
            _cover.localRotation =
                _coverRestRotation
                * Quaternion.Euler(Random.Range(-angle, angle), 0f, Random.Range(-angle, angle));
        }
    }
}
