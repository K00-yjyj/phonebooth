using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 연출용 괴물 모습. 실제 괴물 프리팹을 복사해 AI·네트워크·충돌을 떼고 모델과 애니메이션만 남긴다.
    // 게임 괴물이 바뀌면 같은 프리팹을 쓰므로 트레일러 모습도 따라 바뀐다. Timeline 활성화 트랙으로 켜고 끈다.
    public sealed class TrailerFigure : MonoBehaviour
    {
        [SerializeField]
        private GameObject _prefab;

        private GameObject _visual;

        private void OnEnable()
        {
            if (_visual == null)
            {
                _visual = BuildVisual();
            }

            _visual.SetActive(true);
        }

        private void OnDisable()
        {
            if (_visual != null)
            {
                _visual.SetActive(false);
            }
        }

        // 꺼진 부모 아래에 복사해야 괴물 스크립트의 Awake가 돌지 않는다. 스크립트를 먼저 떼야 의존하는 컴포넌트도 뗄 수 있다.
        private GameObject BuildVisual()
        {
            var holder = new GameObject("TrailerFigureHolder");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var visual = Instantiate(_prefab, holder.transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;

            var scripts = visual.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = scripts.Length - 1; i >= 0; i--)
            {
                DestroyImmediate(scripts[i]);
            }

            foreach (var part in visual.GetComponentsInChildren<Component>(true))
            {
                if (
                    part is Transform
                    || part is Renderer
                    || part is MeshFilter
                    || part is Animator
                    || part is Light
                )
                {
                    continue;
                }

                DestroyImmediate(part);
            }

            visual.transform.SetParent(transform, false);
            Destroy(holder);
            return visual;
        }
    }
}
