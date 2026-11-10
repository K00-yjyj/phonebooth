using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.MapGeneration
{
    // 생성된 맵(GeneratedMap)에 붙는다. 그리는 카메라와 2층 이상 떨어진 층의 렌더러·조명을 끈다.
    // 위아래 한 층은 계단·엘리베이터 틈으로 보일 수 있어 남긴다.
    // 카메라마다 그리기 직전에 맞추므로 다른 층을 비추는 CCTV 화면도 그 층 기준으로 그려진다.
    // 렌더러는 enabled 대신 forceRenderingOff를 써서 다른 기능이 켜고 끄는 상태를 건드리지 않는다.
    public sealed class FloorCulling : MonoBehaviour
    {
        private const float FloorHeight = 9f;
        private const int VisibleFloorRange = 1;

        private sealed class Part
        {
            public Renderer Renderer;
            public Light Light;
            public int MinFloor;
            public int MaxFloor;
            public bool Culled;
        }

        private readonly List<Part> _parts = new List<Part>();
        private int _collectedHierarchyCount = -1;
        private int _appliedFloor = int.MinValue;

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Apply(int.MinValue);
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            // 씬 뷰·미리보기와, 맵 레이어를 그리지 않는 UI 카메라는 층 상태를 바꾸지 않는다.
            if (camera.cameraType != CameraType.Game || (camera.cullingMask & 1) == 0)
            {
                return;
            }

            if (_collectedHierarchyCount != transform.hierarchyCount)
            {
                Collect();
            }

            Apply(FloorOf(camera.transform.position.y));
        }

        // 맵 생성 뒤에도 환풍구 같은 것이 붙으므로 계층이 바뀌면 다시 모은다.
        private void Collect()
        {
            Apply(int.MinValue);
            _parts.Clear();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                // 여러 층에 걸친 것(계단·엘리베이터 통로)은 걸친 층 모두에 속한다.
                // 층 경계의 얇은 판처럼 위아래 0.5m를 빼면 뒤집히는 것은 경계 위아래 두 층에 둔다.
                // 위층 바닥과 아래층 천장이 같은 높이(예: 8.8~9m)라 높이만으로 어느 층 것인지 가릴 수 없다.
                // 한 층에만 두면 바닥이 아래층으로 분류되어, 계단실로 내려다볼 때 꺼진 자리로 하늘이 비친다.
                Bounds bounds = renderer.bounds;
                int min = FloorOf(bounds.min.y + 0.5f);
                int max = FloorOf(bounds.max.y - 0.5f);
                if (max < min)
                {
                    min = FloorOf(bounds.center.y - 0.5f);
                    max = FloorOf(bounds.center.y + 0.5f);
                }

                _parts.Add(
                    new Part
                    {
                        Renderer = renderer,
                        MinFloor = min,
                        MaxFloor = max,
                    }
                );
            }

            foreach (var light in GetComponentsInChildren<Light>(true))
            {
                int floor = FloorOf(light.transform.position.y);
                _parts.Add(
                    new Part
                    {
                        Light = light,
                        MinFloor = floor,
                        MaxFloor = floor,
                    }
                );
            }

            _collectedHierarchyCount = transform.hierarchyCount;
        }

        private int FloorOf(float y)
        {
            return Mathf.FloorToInt((y - transform.position.y) / FloorHeight);
        }

        // int.MinValue는 모두 다시 켠다.
        private void Apply(int floor)
        {
            if (floor == _appliedFloor)
            {
                return;
            }

            _appliedFloor = floor;
            foreach (var part in _parts)
            {
                bool cull =
                    floor != int.MinValue
                    && (
                        part.MaxFloor < floor - VisibleFloorRange
                        || part.MinFloor > floor + VisibleFloorRange
                    );
                if (cull == part.Culled)
                {
                    continue;
                }

                if (part.Renderer != null)
                {
                    part.Renderer.forceRenderingOff = cull;
                    part.Culled = cull;
                }
                else if (part.Light != null)
                {
                    // 조명은 끌 때 켜져 있던 것만 기억했다가 되돌린다. 원래 꺼진 조명을 켜지 않는다.
                    if (cull && part.Light.enabled)
                    {
                        part.Light.enabled = false;
                        part.Culled = true;
                    }
                    else if (!cull)
                    {
                        part.Light.enabled = true;
                        part.Culled = false;
                    }
                }
            }
        }
    }
}
