using UnityEditor;

// 게임 시작 때 맵 생성기가 충돌체로 NavMesh를 굽는데, 메시의 Read/Write가 꺼져 있으면
// "RuntimeNavMeshBuilder: Source mesh ... does not allow read access" 오류가 찍히고 빌드에서는 굽기가 실패한다.
// Git에 올리지 않고 PC마다 임포트하는 키트라서 임포트 설정 대신 여기서 켠다.
internal sealed class ThirdPartyMeshImport : AssetPostprocessor
{
    private const string KitFolder = "Assets/ThirdParty/SciFiWarehouseKit/";

    private void OnPreprocessModel()
    {
        if (assetPath.StartsWith(KitFolder))
        {
            ((ModelImporter)assetImporter).isReadable = true;
        }
    }
}
