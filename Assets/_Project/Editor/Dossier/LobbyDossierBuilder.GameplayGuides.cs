using FactoryEscape.Items;
using FactoryEscape.Missions;
using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FactoryEscape.Editor
{
    public static partial class LobbyDossierBuilder
    {
        private static int TelephoneBatteryCount =>
            AssetDatabase
                .LoadAssetAtPath<MissionSettings>(
                    "Assets/_Project/Data/Missions/MissionSettings.asset"
                )
                .TelephoneRequiredBatteries;

        // Replace only the requested guide leaves; contract, controls and roster references stay intact.
        [MenuItem("Factory Escape/UI/Refresh Telephone and Revival Guides")]
        public static void RefreshGameplayGuides()
        {
            Check(!EditorApplication.isPlaying, "Stop Play before editing the dossier.");
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Frontend/Lobby.unity");
            var dossier = Object.FindFirstObjectByType<LobbyDossier>(FindObjectsInactive.Include);
            var data = new SerializedObject(dossier);
            var pages = data.FindProperty("_pages");
            var binder = (RectTransform)data.FindProperty("_binder").objectReferenceValue;
            pages.arraySize = TotalPages;
            foreach (int index in new[] { 1, 9, 10 })
            {
                var page = pages.GetArrayElementAtIndex(index).objectReferenceValue as GameObject;
                if (index == 10)
                {
                    page = binder.Find("Page11")?.gameObject;
                    if (page == null)
                    {
                        page = DossierUi.Full(binder, "Page11").gameObject;
                    }
                }
                Check(page != null, "Guide page exists: " + index);
                for (int i = page.transform.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(page.transform.GetChild(i).gameObject);
                }
                foreach (string locale in new[] { "ko", "en" })
                {
                    var content = DossierUi.Full(page.transform, locale);
                    var font = Font(locale);
                    if (index == 1)
                    {
                        TelephoneRepairGuide(content, font, locale);
                    }
                    else if (index == 9)
                    {
                        Consumables(content, font, locale);
                    }
                    else
                    {
                        RevivalGuide(content, font, locale);
                    }
                    content.gameObject.SetActive(locale == "en");
                }
                page.SetActive(false);
                pages.GetArrayElementAtIndex(index).objectReferenceValue = page;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void GuideTitle(Transform layer, TMP_FontAsset font, string title)
        {
            Text(
                layer,
                "TutorialTitle",
                title,
                font,
                .330f,
                .150f,
                .520f,
                .062f,
                60,
                _ink,
                TextAlignmentOptions.Center
            );
            Fill(layer, "TutorialTitleRule", .330f, .238f, .520f, .0013f, _red);
        }

        private static void GuideSketch(
            Transform parent,
            string name,
            string file,
            float x,
            float y,
            float width,
            float height
        )
        {
            var texture = Texture(file);
            float scale = Mathf.Min(width * 2688 / texture.width, height * 1520 / texture.height);
            float w = texture.width * scale / 2688,
                h = texture.height * scale / 1520;
            var image = Rect(name, parent, x + (width - w) / 2, y + (height - h) / 2, w, h)
                .gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
        }

        private static TMP_Text GuideStep(
            Transform layer,
            TMP_FontAsset font,
            int number,
            string instruction,
            float y,
            float height,
            bool ko
        )
        {
            Text(
                layer,
                "StepNumber" + number,
                number.ToString("00"),
                font,
                .339f,
                y,
                .038f,
                .043f,
                35,
                _red
            );
            return Text(
                layer,
                "TutorialStep" + number,
                instruction,
                font,
                .387f,
                y,
                .461f,
                height,
                ko ? 36 : 32,
                _ink
            );
        }

        private static void TelephoneRepairGuide(Transform layer, TMP_FontAsset font, string locale)
        {
            bool ko = locale == "ko";
            GuideTitle(layer, font, ko ? "공중전화 수리" : "TELEPHONE REPAIR");
            GuideSketch(
                layer,
                "BrokenBoothSketch",
                "sketch-telephone-battery.png",
                .660f,
                .275f,
                .195f,
                .320f
            );
            GuideSketch(
                layer,
                "RepairBatterySketch",
                "sketch-battery.png",
                .390f,
                .305f,
                .125f,
                .270f
            );
            Text(
                layer,
                "RepairBatteryQuantity",
                "× " + TelephoneBatteryCount,
                font,
                .501f,
                .421f,
                .060f,
                .040f,
                43,
                _ink
            );
            PencilLine(
                layer,
                "BatteryToBooth",
                new Vector2(.570f, .445f),
                new Vector2(.666f, .445f),
                2.2f,
                911
            );
            PencilLine(
                layer,
                "BatteryArrowUp",
                new Vector2(.666f, .445f),
                new Vector2(.655f, .433f),
                2.2f,
                912
            );
            PencilLine(
                layer,
                "BatteryArrowDown",
                new Vector2(.666f, .445f),
                new Vector2(.655f, .457f),
                2.2f,
                913
            );
            Text(
                layer,
                "TelephoneFaultAppearance",
                ko ? "기울어진 간판 · 꺼진 불빛" : "CROOKED SIGN · LIGHTS OUT",
                font,
                .644f,
                .592f,
                .230f,
                .029f,
                ko ? 28 : 25,
                _ink,
                TextAlignmentOptions.Center
            );
            GuideStep(
                layer,
                font,
                1,
                ko ? "배터리 아이템을 획득한다." : "Find a battery item.",
                .645f,
                .044f,
                ko
            );
            GuideStep(
                layer,
                font,
                2,
                ko
                    ? "배터리를 사용해 고장 난 공중전화를 충전하고 수리한다."
                    : "Use the battery to recharge and repair the broken telephone.",
                .699f,
                .044f,
                ko
            );
        }

        private static void RevivalGuide(Transform layer, TMP_FontAsset font, string locale)
        {
            bool ko = locale == "ko";
            GuideTitle(layer, font, ko ? "제세동기" : "DEFIBRILLATOR");
            GuideSketch(
                layer,
                "PortableDefibrillatorSketch",
                "sketch-defibrillator.png",
                .427f,
                .275f,
                .335f,
                .315f
            );
            var insert = GuideStep(layer, font, 1, "", .619f, .044f, ko);
            insert
                .gameObject.AddComponent<DossierSupplyKey>()
                .Initialize(
                    null,
                    ko
                        ? "스테이션에서 [{0}]를 눌러 배터리를 하나씩 넣는다."
                        : "Press [{0}] at the station to insert batteries one by one."
                );
            GuideStep(
                layer,
                font,
                2,
                ko
                    ? "4개가 모이면 마지막으로 넣은 작업자가 제세동기를 받는다."
                    : "The worker who inserts the fourth battery receives the defibrillator.",
                .672f,
                .055f,
                ko
            );
            var revive = GuideStep(layer, font, 3, "", .730f, .070f, ko);
            revive
                .gameObject.AddComponent<DossierSupplyKey>()
                .Initialize(
                    null,
                    ko
                        ? "제세동기 칸을 고르고 사망한 동료를 바라본 뒤,\n[{0}]를 2초간 누른다."
                        : "Select the defibrillator slot and face a fallen teammate.\nHold [{0}] for 2 seconds."
                );
            Text(
                layer,
                "RevivalNote",
                ko
                    ? "동료는 쓰러졌던 자리에서 일어난다. 사용한 제세동기는 사라진다."
                    : "Your teammate gets up where they fell. The defibrillator is consumed.",
                font,
                .387f,
                .805f,
                .461f,
                .028f,
                ko ? 26 : 24,
                _ink
            );
        }
    }
}
