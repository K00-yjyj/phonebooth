using UnityEngine;

// SciFi Warehouse Kit 데모의 같은 이름 클래스와 충돌하지 않게 네임스페이스로 감쌌다(원본 에셋 수정).
namespace ModularHorrorKit
{
    public class LightFlicker : MonoBehaviour
    {
        public Light lightSource;
        public float minIntensity = 0.5f;
        public float maxIntensity = 1.5f;
        public float flickerSpeed = 0.1f;

        private float timer;

        void Update()
        {
            if (!lightSource) return;

            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                lightSource.intensity = Random.Range(minIntensity, maxIntensity);
                timer = flickerSpeed;
            }
        }
    }
}
