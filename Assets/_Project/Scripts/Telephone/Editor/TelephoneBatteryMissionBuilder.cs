using System.Linq;
using FactoryEscape.Missions;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Object = UnityEngine.Object;

namespace FactoryEscape.Telephone.Editor
{
    public static class TelephoneBatteryMissionBuilder
    {
        private const string MissionPath =
            "Assets/_Project/Prefabs/Missions/TelephoneBatteryMission.prefab";

        [MenuItem("Factory Escape/Telephone/Build Battery Repair Mission")]
        public static void Build()
        {
            TelephoneBoothDamageBuilder.Build();
            TelephoneBatteryDisplayBuilder.Build();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MissionPath);
            if (prefab == null)
            {
                var root = new GameObject(
                    "TelephoneBatteryMission",
                    typeof(NetworkObject),
                    typeof(TelephoneBatteryMission)
                );
                prefab = PrefabUtility.SaveAsPrefabAsset(root, MissionPath);
                Object.DestroyImmediate(root);
            }
            var network = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(
                "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset"
            );
            if (!network.PrefabList.Any(entry => entry.Prefab == prefab))
            {
                network.Add(new NetworkPrefab { Prefab = prefab });
                EditorUtility.SetDirty(network);
            }
            var settings = AssetDatabase.LoadAssetAtPath<MissionSettings>(
                "Assets/_Project/Data/Missions/MissionSettings.asset"
            );
            var data = new SerializedObject(settings);
            var entries = data.FindProperty("_missions");
            int index = -1;
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (
                    entries
                        .GetArrayElementAtIndex(i)
                        .FindPropertyRelative("Prefab")
                        .objectReferenceValue == prefab.GetComponent<NetworkObject>()
                )
                {
                    index = i;
                }
            }
            if (index < 0)
            {
                index = entries.arraySize++;
            }
            var item = entries.GetArrayElementAtIndex(index);
            item.FindPropertyRelative("Prefab").objectReferenceValue =
                prefab.GetComponent<NetworkObject>();
            item.FindPropertyRelative("Weight").floatValue = 1f;
            item.FindPropertyRelative("MaxPerGame").intValue = 1;
            item.FindPropertyRelative("MinPlayers").intValue = 1;
            data.ApplyModifiedPropertiesWithoutUndo();
            AddStrings();
            AssetDatabase.SaveAssetIfDirty(network);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        private static void AddStrings()
        {
            string[,] strings =
            {
                {
                    "interactionInsertBoothBattery",
                    "배터리 충전하기 (남은 {floor}개)",
                    "CHARGE WITH BATTERY ({floor} LEFT)",
                },
                {
                    "hudBoothNeedsBattery",
                    "배터리를 주워 선택해 주세요 (남은 {floor}개)",
                    "PICK UP AND SELECT A BATTERY ({floor} LEFT)",
                },
                { "pdaMissionTelephoneBattery", "전화부스 충전", "BOOTH CHARGING" },
                { "pdaMissionBattery", "배터리", "BATTERY" },
                { "pdaMissionNeedsBattery", "충전 필요", "NO POWER" },
                { "pdaMissionCharged", "충전 완료", "CHARGED" },
                { "phoneBatteryLow", "배터리 부족", "LOW BATTERY" },
                {
                    "phoneBatteryRemaining",
                    "배터리 {remaining}개 필요",
                    "BATTERIES NEEDED: {remaining}",
                },
            };
            foreach (var locale in new[] { "ko", "en" })
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>(
                    "Assets/_Project/Settings/Localization/Frontend_" + locale + ".asset"
                );
                for (int i = 0; i < strings.GetLength(0); i++)
                {
                    string value = strings[i, locale == "ko" ? 1 : 2];
                    table.AddEntry(strings[i, 0], value).IsSmart = value.Contains("{");
                }
                EditorUtility.SetDirty(table);
                EditorUtility.SetDirty(table.SharedData);
                AssetDatabase.SaveAssetIfDirty(table);
                AssetDatabase.SaveAssetIfDirty(table.SharedData);
            }
        }
    }
}
