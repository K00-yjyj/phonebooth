using FactoryEscape.Missions;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.Trailer
{
    // 유리미로 바닥의 안전한 길(초록 칸)을 컷 카메라에도 보이게 한다.
    // 게임에서는 관찰 복도 안의 카메라만 길을 보지만(GlassMazeMission), 트레일러는 미로 방 안에서도 길을 보여 준다.
    // 미션이 카메라마다 길을 끈 다음에 불리도록 미션보다 늦게 구독하고, 이 컷 카메라일 때만 다시 켠다.
    public sealed class TrailerMazePathView : MonoBehaviour
    {
        // GlassMazeMission 아래 바닥 길 칸들의 부모 이름.
        private const string FloorPathName = "Floor Path";

        [SerializeField]
        private Camera _viewer;

        private Renderer[] _cells;

        private void OnEnable()
        {
            var mission = FindFirstObjectByType<GlassMazeMission>();
            var floorPath = mission != null ? mission.transform.Find(FloorPathName) : null;
            _cells = floorPath != null ? floorPath.GetComponentsInChildren<Renderer>(true) : null;
            if (_cells == null)
            {
                Debug.LogWarning("[Trailer] 유리미로 바닥 길을 찾지 못했습니다.");
                return;
            }

            RenderPipelineManager.beginCameraRendering += ShowPath;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= ShowPath;
        }

        private void ShowPath(ScriptableRenderContext context, Camera viewer)
        {
            if (viewer != _viewer)
            {
                return;
            }

            // 판이 끝나 미로가 사라졌으면 더 그리지 않는다.
            if (_cells.Length == 0 || _cells[0] == null)
            {
                RenderPipelineManager.beginCameraRendering -= ShowPath;
                return;
            }

            // 길이 아닌 칸은 미션이 Renderer를 꺼 두므로 켜진 칸만 보인다.
            foreach (var cell in _cells)
            {
                cell.forceRenderingOff = false;
            }
        }
    }
}
