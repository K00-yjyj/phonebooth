using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.MapGeneration
{
    // 맵 생성기가 쓰는 방 프리팹과 부품 목록. 빌드에서는 폴더를 뒤질 수 없으므로 여기에 직접 넣어 둔다.
    // 방 역할(시작 엘리베이터·계단실 등)은 생성기가 프리팹 이름으로 구분한다.
    [CreateAssetMenu(fileName = "RoomCatalog", menuName = "FactoryEscape/Map/Room Catalog")]
    public sealed class RoomCatalog : ScriptableObject
    {
        // 일반 방(시작·계단·엘리베이터·복도·통로 조각 외)의 등장 규칙. 목록에 없는 방은 가중치 1, 제한 없음이다.
        [System.Serializable]
        public sealed class RoomRule
        {
            public GameObject Room;

            // 다른 일반 방과 비교한 뽑힐 확률. 0이면 나오지 않는다.
            [Min(0f)]
            public float Weight = 1f;

            // 한 맵에 이만큼은 꼭 나온다. 못 넣은 배치는 버리고 다음 시도로 다시 만든다.
            [Min(0)]
            public int MinPerMap;

            // 한 맵에 나올 수 있는 최대 개수. 0이면 제한 없음.
            [Min(0)]
            public int MaxPerMap;
        }

        [SerializeField]
        private GameObject[] _rooms;

        [SerializeField]
        private RoomRule[] _roomRules = System.Array.Empty<RoomRule>();

        // 맵 전체 미션 자리(일반 + 방 전용)가 이보다 적으면 그 배치를 버리고 다시 만든다. 0이면 검사하지 않는다.
        // MissionSettings의 가장 높은 스테이지 최대 미션 수 이상으로 둔다.
        [SerializeField, Min(0)]
        private int _minMissionSpots;

        [SerializeField]
        private GameObject _closedDoorWall; // 연결되지 않은 문을 막는 벽

        [SerializeField]
        private GameObject _plainWall; // 통로 조각의 안 쓰는 쪽을 막는 벽

        [SerializeField]
        private Material _markerMaterial; // 스폰 위치 임시 표시 도형

        [SerializeField]
        private GameObject _recoveryItem; // 정신력·스태미너 회복 아이템 자리에 둘 모델 (캔)

        [SerializeField]
        private float _recoveryScale = 1f; // 회복 아이템 모델 크기 배율

        [SerializeField]
        private GameObject _batteryItem; // 손전등 배터리 자리에 둘 모델

        [SerializeField]
        private float _batteryScale = 1f; // 배터리 모델 크기 배율

        [SerializeField]
        private Material _itemOutline; // 아이템 둘레에 그리는 외곽선

        public IReadOnlyList<GameObject> Rooms => _rooms;
        public IReadOnlyList<RoomRule> RoomRules => _roomRules;
        public int MinMissionSpots => _minMissionSpots;
        public GameObject ClosedDoorWall => _closedDoorWall;
        public GameObject PlainWall => _plainWall;
        public Material MarkerMaterial => _markerMaterial;
        public GameObject RecoveryItem => _recoveryItem;
        public float RecoveryScale => _recoveryScale;
        public GameObject BatteryItem => _batteryItem;
        public float BatteryScale => _batteryScale;
        public Material ItemOutline => _itemOutline;
    }
}
