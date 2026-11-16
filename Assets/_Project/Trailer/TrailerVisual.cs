using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FactoryEscape.Trailer
{
    // 실제 게임 오브젝트를 복사해 겉모습과 애니메이션만 남긴다. 연출용 괴물·팀원이 같이 쓴다.
    public static class TrailerVisual
    {
        // 꺼진 부모 아래에 복사해야 원본 스크립트의 Awake가 돌지 않는다. 스크립트를 먼저 떼야 의존하는 컴포넌트도 뗄 수 있다.
        // keepScript 형식의 게임 스크립트는 꺼진 채로 남긴다. 꺼져 있어도 Awake는 돌아 준비(메시 나누기 등)는 하고,
        // Update·OnEnable은 돌지 않으므로 트레일러 쪽에서 필요한 순간만 부른다(TrailerNeckLunge).
        // 그 스크립트가 RequireComponent로 요구하는 컴포넌트(괴물 AI·NavMeshAgent 등)는 뗄 수 없어 꺼 둔다.
        public static GameObject Copy(
            GameObject source,
            Transform parent,
            bool keepLights,
            Type keepScript = null
        )
        {
            var holder = new GameObject("TrailerVisualHolder");
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            var visual = Object.Instantiate(source, holder.transform);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;

            var kept = new HashSet<Type>();
            if (keepScript != null)
            {
                AddRequired(keepScript, kept);
            }

            var scripts = visual.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = scripts.Length - 1; i >= 0; i--)
            {
                if (IsKept(scripts[i], kept))
                {
                    scripts[i].enabled = false;
                    continue;
                }

                Object.DestroyImmediate(scripts[i]);
            }

            foreach (var part in visual.GetComponentsInChildren<Component>(true))
            {
                if (
                    part is Transform
                    || part is Renderer
                    || part is MeshFilter
                    || part is Animator
                    || part is MonoBehaviour
                    || (keepLights && part is Light)
                )
                {
                    continue;
                }

                if (IsKept(part, kept))
                {
                    if (part is Behaviour behaviour)
                    {
                        behaviour.enabled = false;
                    }

                    continue;
                }

                Object.DestroyImmediate(part);
            }

            visual.transform.SetParent(parent, false);
            Object.Destroy(holder);
            return visual;
        }

        private static bool IsKept(Component part, HashSet<Type> kept)
        {
            foreach (var type in kept)
            {
                if (type.IsInstanceOfType(part))
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddRequired(Type type, HashSet<Type> kept)
        {
            if (type == null || !kept.Add(type))
            {
                return;
            }

            foreach (
                RequireComponent require in type.GetCustomAttributes(typeof(RequireComponent), true)
            )
            {
                AddRequired(require.m_Type0, kept);
                AddRequired(require.m_Type1, kept);
                AddRequired(require.m_Type2, kept);
            }
        }
    }
}
