using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 빌드의 런타임 NavMesh 굽기는 Read/Write가 꺼진 메시의 MeshCollider를 빼므로 계단·소품을 괴물이 못 쓴다.
// SciFi Warehouse Kit은 Git에 없어 FBX 설정을 각자 바꾸면 공유되지 않으므로, 불러올 때 자동으로 켠다.
internal sealed class KitMeshReadWritePostprocessor : AssetPostprocessor
{
    private const string MeshFolder = "Assets/ThirdParty/SciFiWarehouseKit/Art/Meshes/";

    // 방 프리팹에서 MeshCollider로 쓰는 FBX
    private static readonly HashSet<string> _readableModels = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        MeshFolder + "Props/Crates Barrels Pallets/Barrel.fbx",
        MeshFolder + "Props/Ducts/Duct Straight.fbx",
        MeshFolder + "Props/Misc Props/Cart.fbx",
        MeshFolder + "Props/Misc Props/Fire Extinguisher.fbx",
        MeshFolder + "Structures/Catwalk/CatWalk Stairs.fbx",
        MeshFolder + "Structures/Catwalk/Catwalk Corner.fbx",
        MeshFolder + "Structures/Walls/Wall Fan.fbx",
    };

    private void OnPreprocessModel()
    {
        if (_readableModels.Contains(assetPath))
        {
            ((ModelImporter)assetImporter).isReadable = true;
        }
    }

    // 이 스크립트가 들어오기 전에 Read/Write 꺼진 채로 임포트한 PC는 한 번 다시 불러와야 적용된다.
    [InitializeOnLoadMethod]
    private static void ReimportUnreadableModels()
    {
        EditorApplication.delayCall += () =>
        {
            foreach (string path in _readableModels)
            {
                bool hasUnreadableMesh = AssetDatabase
                    .LoadAllAssetsAtPath(path)
                    .OfType<Mesh>()
                    .Any(mesh => !mesh.isReadable);
                if (hasUnreadableMesh)
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
            }
        };
    }
}
