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

        // 판마다 고르는 맵 종류. 크기와 모양(가로·세로 칸 수), 방 수, 전화부스 수가 다르다.
        [System.Serializable]
        public sealed class MapLayout
        {
            public string Name = "Default";

            // 다른 맵 종류와 비교한 뽑힐 확률. 0이면 나오지 않는다.
            [Min(0f)]
            public float Weight = 1f;

            // 0보다 크면 Weight와 상관없이 판마다 이 확률(0~1)로 먼저 뽑는다. 다른 맵 종류 수가 단계마다 달라도 확률이 그대로다.
            // 뽑히지 않은 판에는 실패했을 때의 대체 후보에도 넣지 않는다. 확률 맵끼리는 구간을 나눠 써서 서로의 확률을 줄이지 않는다(합이 1 이하).
            [Range(0f, 1f)]
            public float Chance;

            // 층 하나의 크기(1칸 = 6m). 가로·세로를 다르게 두면 길쭉한 건물이 된다.
            [Min(6)]
            public int Width = 10;

            [Min(6)]
            public int Depth = 10;

            // 층마다 붙일 방 수(통로 조각 제외). 칸 수에 비해 많으면 생성 실패가 늘어난다.
            [Min(3)]
            public int MinRooms = 6;

            [Min(3)]
            public int MaxRooms = 10;

            // 층마다 만들어 볼 순환 고리 수. 고리는 통로 조각으로 잇기도 하므로 크면 1칸 통로가 늘어난다.
            [Min(0)]
            public int MinLoops = 1;

            [Min(0)]
            public int MaxLoops = 2;

            // 층마다 놓을 전화부스 수. 후보 자리가 이보다 적은 배치는 버리고 다시 만든다.
            [Min(1)]
            public int TelephonesPerFloor = 1;

            // 건물 전체가 고리인 순환형 맵. 1층은 좌우로 갈리고, 2층 가운데가 둘을 잇고,
            // 3층은 양 끝 계단탑으로만 1층과 이어진다. 방 수는 1층 한쪽·2층에는 절반만 쓴다.
            // 가로 17칸 이상이어야 구역이 겹치지 않는다(TempMapGenerator.RingZoneOf).
            public bool Ring;

            // 백룸 모드. 1층 하나를 방으로 빈틈없이 채우고 방 벽을 모두 걷어 탁 트인 홀로 만든다.
            // 가장자리를 넘으면 반대편으로 이어지고(BackroomsMap), 조명은 그림자 없이 이상할 만큼 밝다. PDA 지도는 안 나온다.
            public bool Backrooms;

            // 안개 맵. 배치는 일반 맵과 같고, 짙은 안개로 몇 m 앞만 보인다(FogMap).
            public bool Fog;

            // 정전 맵. 배치는 일반 맵과 같고, 방 조명이 꺼져 비상등 몇 개와 손전등만 남는다(BlackoutMap).
            public bool Blackout;

            // 이 단계(완료한 판 수 + 1)부터 나온다. 어려운 맵을 뒤 단계에만 내보낼 때 올린다.
            [Min(1)]
            public int MinStage = 1;
        }

        // 판마다 방 바닥에 흩어 놓는 잡동사니(드럼통·상자 등). 방이 텅 비어 보이지 않게 한다.
        [System.Serializable]
        public sealed class Clutter
        {
            public GameObject Prefab;

            // 다른 잡동사니와 비교한 뽑힐 확률. 0이면 나오지 않는다.
            [Min(0f)]
            public float Weight = 1f;

            // 켜면 아무 방향으로나 돌린다(드럼통처럼 둥근 것). 끄면 벽과 나란히 두고 조금만 비튼다.
            public bool FreeRotation;
        }

        [SerializeField]
        private GameObject[] _rooms;

        [SerializeField]
        private Clutter[] _clutter = System.Array.Empty<Clutter>();

        // 방 1칸(6x6m)마다 놓아 볼 잡동사니 수. 문 사이 길과 스폰 자리 주변에 걸리면 덜 놓인다.
        [SerializeField, Min(0f)]
        private float _clutterPerCell = 1f;

        // 잡동사니를 두지 않을 방. 미로·밸브방처럼 안 구조가 미션과 맞물린 방을 넣는다.
        // 시작 엘리베이터·층 이동 엘리베이터·계단실·통로 조각은 넣지 않아도 빠진다.
        [SerializeField]
        private GameObject[] _noClutterRooms = System.Array.Empty<GameObject>();

        // 비어 있으면 예전 기본값(60x60m, 방 6~10개, 전화부스 층마다 1개) 한 종류만 쓴다.
        [SerializeField]
        private MapLayout[] _layouts = System.Array.Empty<MapLayout>();

        [SerializeField]
        private RoomRule[] _roomRules = System.Array.Empty<RoomRule>();

        // 맵 전체 미션 자리(일반 + 방 전용)가 이보다 적으면 그 배치를 버리고 다시 만든다. 0이면 검사하지 않는다.
        // MissionSettings의 가장 높은 스테이지 최대 미션 수 이상으로 둔다.
        [SerializeField, Min(0)]
        private int _minMissionSpots;

        // 이 테마 방 안의 모든 Light 세기에 곱하는 배율. 공장(호러)은 0.9, 오피스는 1이다. 방 프리팹·빌더 값은 그대로 둔다.
        [SerializeField, Range(0f, 2f)]
        private float _lightIntensityScale = 1f;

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

        // 층마다 남길 드럼통 수와 드럼통 프리팹. 남긴 드럼통은 모두 숨는 통이 되고 나머지는 지운다.
        // 드럼통이 잡동사니로 흔한 호러 맵만 1 이상, 오피스는 0(드럼통을 건드리지 않음)이다.
        [SerializeField, Min(0)]
        private int _hidingBarrelsPerFloor;

        [SerializeField]
        private GameObject _hidingBarrelModel;

        public IReadOnlyList<GameObject> Rooms => _rooms;
        public IReadOnlyList<RoomRule> RoomRules => _roomRules;
        public IReadOnlyList<MapLayout> Layouts => _layouts;
        public IReadOnlyList<Clutter> ClutterItems => _clutter;
        public float ClutterPerCell => _clutterPerCell;
        public IReadOnlyList<GameObject> NoClutterRooms => _noClutterRooms;
        public int MinMissionSpots => _minMissionSpots;

        public float LightIntensityScale => _lightIntensityScale;
        public GameObject ClosedDoorWall => _closedDoorWall;
        public GameObject PlainWall => _plainWall;
        public Material MarkerMaterial => _markerMaterial;
        public GameObject RecoveryItem => _recoveryItem;
        public float RecoveryScale => _recoveryScale;
        public GameObject BatteryItem => _batteryItem;
        public float BatteryScale => _batteryScale;
        public Material ItemOutline => _itemOutline;
        public int HidingBarrelsPerFloor => _hidingBarrelsPerFloor;
        public GameObject HidingBarrelModel => _hidingBarrelModel;
    }
}
