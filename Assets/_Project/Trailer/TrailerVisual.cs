using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 실제 게임 오브젝트를 복사해 겉모습과 애니메이션만 남긴다. 연출용 괴물·팀원이 같이 쓴다.
    public static class TrailerVisual
    {
        // 꺼진 부모 아래에 복사해야 원본 스크립트의 Awake가 돌지 않는다. 스크립트를 먼저 떼야 의존하는 컴포넌트도 뗄 수 있다.
        public static GameObject Copy(GameObject source, Transform parent, bool keepLights)
        {
            var holder = new GameObject("TrailerVisualHolder");
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            var visual = Object.Instantiate(source, holder.transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;

            var scripts = visual.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = scripts.Length - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(scripts[i]);
            }

            foreach (var part in visual.GetComponentsInChildren<Component>(true))
            {
                if (
                    part is Transform
                    || part is Renderer
                    || part is MeshFilter
                    || part is Animator
                    || (keepLights && part is Light)
                )
                {
                    continue;
                }

                Object.DestroyImmediate(part);
            }

            visual.transform.SetParent(parent, false);
            Object.Destroy(holder);
            return visual;
        }
    }
}
