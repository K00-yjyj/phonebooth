using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.MapGeneration
{
    // 맵 생성기가 쓰는 방 프리팹과 부품 목록. 빌드에서는 폴더를 뒤질 수 없으므로 여기에 직접 넣어 둔다.
    // 방 역할(시작 엘리베이터·계단실 등)은 생성기가 프리팹 이름으로 구분한다.
    [CreateAssetMenu(fileName = "RoomCatalog", menuName = "FactoryEscape/Map/Room Catalog")]
    public sealed class RoomCatalog : ScriptableObject
    {
        [SerializeField]
        private GameObject[] _rooms;

        [SerializeField]
        private GameObject _closedDoorWall; // 연결되지 않은 문을 막는 벽

        [SerializeField]
        private GameObject _plainWall; // 통로 조각의 안 쓰는 쪽을 막는 벽

        [SerializeField]
        private Material _markerMaterial; // 스폰 위치 임시 표시 도형

        public IReadOnlyList<GameObject> Rooms => _rooms;
        public GameObject ClosedDoorWall => _closedDoorWall;
        public GameObject PlainWall => _plainWall;
        public Material MarkerMaterial => _markerMaterial;
    }
}
