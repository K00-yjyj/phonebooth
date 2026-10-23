using UnityEngine;

namespace FactoryEscape.Monster.Learning
{
    // 학습 씬 확인용. 판마다 새로 생기는 괴물을 찾아 뒤쪽 위에서 따라간다.
    // 높이는 층 높이(9 m)보다 낮게 둬야 윗층 바닥에 가리지 않는다.
    public sealed class TrainingCameraFollow : MonoBehaviour
    {
        [SerializeField]
        private Vector3 _offset = new Vector3(0f, 4f, -5f);

        [SerializeField]
        private float _followSharpness = 4f;

        private Transform _target;

        private void LateUpdate()
        {
            if (_target == null)
            {
                MonsterBrain monster = FindFirstObjectByType<MonsterBrain>();
                if (monster == null)
                {
                    return;
                }

                _target = monster.transform;
                transform.position = _target.position + _offset;
            }

            Vector3 wanted = _target.position + _offset;
            transform.position = Vector3.Lerp(
                transform.position,
                wanted,
                1f - Mathf.Exp(-_followSharpness * Time.deltaTime)
            );
            transform.LookAt(_target.position + Vector3.up);
        }
    }
}
