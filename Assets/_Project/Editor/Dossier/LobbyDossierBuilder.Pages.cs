using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FactoryEscape.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.Editor
{
    public static partial class LobbyDossierBuilder
    {
        const string Out = "Assets/_Project/UI/Frontend/Dossier/";
        static readonly Color _ink = DossierUi.Ink;
        static readonly Color _red = DossierUi.Red;

        static Material PencilMaterial()
        {
            const string Path = Out + "MazePencil.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(Path);
            if (material != null)
            {
                return material;
            }

            var shader = Shader.Find("UI/DossierPencil");
            Check(shader != null, "tutorial pencil shader is available");
            material = new Material(shader) { name = "MazePencil" };
            AssetDatabase.CreateAsset(material, Path);
            return material;
        }

        static void Check(bool value, string message)
        {
            if (!value)
            {
                throw new InvalidOperationException(message);
            }
        }

        sealed class MissionPage
        {
            public string Id;
            public string TitleKo;
            public string TitleEn;
            public string[] StepsKo;
            public string[] StepsEn;

            public MissionPage(
                string id,
                string titleKo,
                string titleEn,
                string[] stepsKo,
                string[] stepsEn
            )
            {
                Id = id;
                TitleKo = titleKo;
                TitleEn = titleEn;
                StepsKo = stepsKo;
                StepsEn = stepsEn;
            }
        }

        const int TotalPages = 11;

        static readonly MissionPage[] _pages =
        {
            new MissionPage(
                "telephone",
                "공중전화 수리",
                "TELEPHONE REPAIR",
                Array.Empty<string>(),
                Array.Empty<string>()
            ),
            new MissionPage(
                "repair",
                "일반 수리",
                "REPAIR",
                new[]
                {
                    "장치를 바라보고 수리를 길게 누른다.",
                    "한 사람은 절반까지만 수리할 수 있다.",
                    "다른 팀원이 이어서 수리를 마친다.",
                },
                new[]
                {
                    "Hold the repair control while facing the device.",
                    "Each worker can repair up to half.",
                    "Another worker must finish the repair.",
                }
            ),
            new MissionPage(
                "generator",
                "발전기 수리",
                "GENERATOR REPAIR",
                new[]
                {
                    "흩어진 발전기 부품을 찾는다.",
                    "모은 부품을 발전기에 하나씩 끼운다.",
                    "모두 끼우면 시동을 길게 누른다.",
                },
                new[]
                {
                    "Find the scattered generator parts.",
                    "Insert the collected parts one at a time.",
                    "Once all are fitted, hold the start control.",
                }
            ),
            new MissionPage(
                "keypad",
                "보안 코드",
                "SECURITY CODE",
                new[]
                {
                    "정보 단말기의 네 자리 코드를 확인한다.",
                    "코드가 바뀌기 전에 동료에게 전달한다.",
                    "키패드에 입력하고 OK를 누른다.",
                },
                new[]
                {
                    "Read the four-digit code on the terminal.",
                    "Relay it before the code changes.",
                    "Enter it on the keypad and press OK.",
                }
            ),
            new MissionPage(
                "valve",
                "압력 조절",
                "PRESSURE CONTROL",
                new[]
                {
                    "정보 단말기의 목표 압력을 확인한다.",
                    "밸브와 배출 레버로 압력을 맞춘다.",
                    "목표가 바뀌기 전에 확정 버튼을 누른다.",
                },
                new[]
                {
                    "Read the target pressure on the terminal.",
                    "Adjust it with the wheel and release lever.",
                    "Confirm before the target changes.",
                }
            ),
            new MissionPage(
                "switchboard",
                "배전반 수리",
                "SWITCHBOARD REPAIR",
                new[]
                {
                    "부스 앞 메모를 등록한 뒤 수화기를 든다.",
                    "수리 메모의 도형과 번호를 동료에게 전달한다.",
                    "배전반의 네 선을 알맞은 단자에 꽂는다.",
                },
                new[]
                {
                    "Register the booth note, then lift its handset.",
                    "Open Service Notes. Relay the symbol-number pairs.",
                    "Plug all four wires into the matching sockets.",
                }
            ),
            new MissionPage(
                "glassmaze",
                "유리 미로",
                "GLASS MAZE",
                new[]
                {
                    "한 명은 관찰 복도에 남아 안전한 길을 알려준다.",
                    "안으로 들어간 작업자는 안전한 칸을 볼 수 없다.\n동료의 안내를 듣고 한 칸씩 이동한다.",
                    "끝의 버튼을 눌러 작업을 완료한다.",
                },
                new[]
                {
                    "One worker stays in the observation corridor to guide.",
                    "The worker inside cannot see which tiles are safe.\nFollow your teammate's directions, one tile at a time.",
                    "Reach the end and press the button to finish.",
                }
            ),
        };

        static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(x, 1 - y - h);
            rect.anchorMax = new Vector2(x + w, 1 - y);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        static TMP_Text Text(
            Transform parent,
            string name,
            string value,
            TMP_FontAsset font,
            float x,
            float y,
            float w,
            float h,
            float size,
            Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft
        )
        {
            var text = Rect(name, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.text = value;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        static void Fill(
            Transform parent,
            string name,
            float x,
            float y,
            float w,
            float h,
            Color color
        )
        {
            var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        static void Frame(
            Transform parent,
            string name,
            float x,
            float y,
            float w,
            float h,
            Color color,
            float thickness = 2f
        )
        {
            var bounds = ((RectTransform)parent).rect;
            float tx = thickness / Mathf.Max(1, bounds.width);
            float ty = thickness / Mathf.Max(1, bounds.height);
            Fill(parent, name + "Top", x, y, w, ty, color);
            Fill(parent, name + "Bottom", x, y + h - ty, w, ty, color);
            Fill(parent, name + "Left", x, y, tx, h, color);
            Fill(parent, name + "Right", x + w - tx, y, tx, h, color);
        }

        static void Tutorial(
            Transform layer,
            TMP_FontAsset font,
            string locale,
            MissionPage page,
            int pageNumber,
            Texture2D sketch,
            Texture2D mazeRoute,
            Material pencilMaterial
        )
        {
            bool ko = locale == "ko";
            bool telephone = page.Id == "telephone";
            if (telephone)
            {
                TelephoneRepairGuide(layer, font, locale);
                return;
            }
            Text(
                layer,
                "TutorialTitle",
                ko ? page.TitleKo : page.TitleEn,
                font,
                .330f,
                .150f,
                .530f,
                .062f,
                ko ? 64 : 58,
                _ink,
                TextAlignmentOptions.Center
            );
            if (page.StepsKo.Length == 0 && page.StepsEn.Length == 0)
            {
                return;
            }
            Fill(layer, "TutorialTitleRule", .330f, .238f, .520f, .0013f, _red);
            float diagramX = .360f;
            float diagramWidth = .480f;
            float sourceWidth = sketch.width;
            float scale = Mathf.Min(
                diagramWidth * 2688f / sourceWidth,
                .330f * 1520f / sketch.height
            );
            float width = sourceWidth * scale / 2688f;
            float height = sketch.height * scale / 1520f;
            var image = Rect(
                "ActualDeviceLineSketch",
                layer,
                diagramX + (diagramWidth - width) * .5f,
                .285f + (.330f - height) * .5f,
                width,
                height
            )
                .gameObject.AddComponent<RawImage>();
            image.texture = sketch;
            image.color = new Color(.15f, .14f, .12f, .95f);
            image.raycastTarget = false;

            if (page.Id == "generator")
            {
                const float PartSplit = .68f;
                const float PartSpacing = .030f;
                float sketchLeft = diagramX + (diagramWidth - width) * .5f;
                image.uvRect = new UnityEngine.Rect(0, 0, PartSplit, 1);
                var imageMax = image.rectTransform.anchorMax;
                imageMax.x = sketchLeft + width * PartSplit;
                image.rectTransform.anchorMax = imageMax;
                image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
                var partSide = Rect(
                    "GeneratorPartSideView",
                    layer,
                    sketchLeft + width * PartSplit + PartSpacing,
                    .285f + (.330f - height) * .5f,
                    width * (1 - PartSplit),
                    height
                )
                    .gameObject.AddComponent<RawImage>();
                partSide.texture = sketch;
                partSide.uvRect = new UnityEngine.Rect(PartSplit, 0, 1 - PartSplit, 1);
                partSide.color = image.color;
                partSide.raycastTarget = false;
                string partFile = Out + "sketch-generator-part-top.png";
                var partTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(partFile);
                partTexture.filterMode = FilterMode.Bilinear;
                var partTop = Rect(
                    "GeneratorPartTopView",
                    layer,
                    .660f + PartSpacing,
                    .322f,
                    .086f,
                    .152f
                )
                    .gameObject.AddComponent<RawImage>();
                partTop.texture = partTexture;
                partTop.color = image.color;
                partTop.raycastTarget = false;
                Check(
                    partTexture.width == partTexture.height,
                    "generator part top view preserves its square aspect"
                );
            }

            if (page.Id == "glassmaze")
            {
                var route = Rect(
                    "MazeExampleSafePath",
                    layer,
                    .360f + (.480f - width) * .5f,
                    .285f + (.330f - height) * .5f,
                    width,
                    height
                )
                    .gameObject.AddComponent<RawImage>();
                route.texture = mazeRoute;
                route.material = pencilMaterial;
                route.raycastTarget = false;
                route.transform.SetSiblingIndex(image.transform.GetSiblingIndex());
            }

            string[] steps = ko ? page.StepsKo : page.StepsEn;
            bool glassMaze = page.Id == "glassmaze";
            for (int i = 0; i < steps.Length; i++)
            {
                float y = .642f + i * .052f;
                if (glassMaze)
                {
                    y = new[] { .620f, .669f, .744f }[i];
                }
                float stepHeight = (glassMaze && i == 1) ? .074f : .044f;
                Text(
                    layer,
                    "StepNumber" + i,
                    (i + 1).ToString("00"),
                    font,
                    .339f,
                    y,
                    .038f,
                    .044f,
                    35,
                    _red
                );
                Text(
                    layer,
                    "TutorialStep" + i,
                    steps[i],
                    font,
                    .387f,
                    y,
                    .461f,
                    stepHeight,
                    ko ? 38 : 34,
                    _ink
                );
            }
            string warning = ko
                ? "잘못된 칸을 밟으면 경보가 울려 괴물을 불러들인다."
                : "Wrong tiles trigger an alarm that attracts monsters.";
            if (glassMaze)
            {
                Fill(layer, "MazeAlarmMargin", .375f, .795f, .001f, .025f, _red);
                Text(
                    layer,
                    "MazeAlarmWarning",
                    warning,
                    font,
                    .387f,
                    .793f,
                    .461f,
                    .033f,
                    ko ? 30 : 29,
                    _red
                );
            }
        }

        static void Consumables(Transform layer, TMP_FontAsset font, string locale)
        {
            bool ko = locale == "ko";
            Text(
                layer,
                "SuppliesTitle",
                ko ? "소모품" : "SUPPLIES",
                font,
                .330f,
                .150f,
                .520f,
                .062f,
                ko ? 64 : 58,
                _ink,
                TextAlignmentOptions.Center
            );
            Fill(layer, "SuppliesTitleRule", .330f, .238f, .520f, .0013f, _red);
            string[] ids = { "battery", "cola" };
            string[] titles = ko ? new[] { "배터리", "콜라캔" } : new[] { "BATTERY", "COLA CAN" };
            string[] effects = ko
                ? new[]
                {
                    "공중전화 · 배터리 " + TelephoneBatteryCount + "개로 수리",
                    "다친 체력을 모두 회복한다.",
                }
                : new[]
                {
                    "TELEPHONE · " + TelephoneBatteryCount + " battery per repair",
                    "Fully restores your health.",
                };
            string[] instructions = ko
                ? new[] { "배터리 칸 선택 · 손전등 완충", "콜라캔 칸을 고른 뒤 마신다." }
                : new[]
                {
                    "Select battery slot · fully recharge",
                    "Select the cola slot, then drink.",
                };
            string[] limits = ko
                ? new[] { "제세동기 · 스테이션에 4개 투입", "다치지 않았다면 마실 수 없다." }
                : new[]
                {
                    "DEFIBRILLATOR · 4 batteries at the station",
                    "Cannot be used at full health.",
                };
            var rendered = new List<string> { ko ? "소모품" : "SUPPLIES" };
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? .330f : .610f;
                const float ColumnWidth = .240f;
                Text(
                    layer,
                    "SupplyName" + i,
                    "<size=70%><color=#713C2C>0" + (i + 1) + "</color></size>  " + titles[i],
                    font,
                    x,
                    .329f,
                    ColumnWidth,
                    .044f,
                    44,
                    _ink,
                    TextAlignmentOptions.Center
                );
                string sketchPath = Out + "sketch-" + ids[i] + ".png";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(sketchPath);
                texture.filterMode = FilterMode.Bilinear;
                var pixels = texture.GetPixels32();
                int minX = texture.width,
                    minY = texture.height,
                    maxX = -1,
                    maxY = -1;
                for (int py = 0; py < texture.height; py++)
                {
                    for (int px = 0; px < texture.width; px++)
                    {
                        if (pixels[py * texture.width + px].a > 25)
                        {
                            minX = Math.Min(minX, px);
                            maxX = Math.Max(maxX, px);
                            minY = Math.Min(minY, py);
                            maxY = Math.Max(maxY, py);
                        }
                    }
                }
                Check(maxX > minX && maxY > minY, ids[i] + " has visible pencil strokes");
                minX = Math.Max(0, minX - 10);
                minY = Math.Max(0, minY - 10);
                maxX = Math.Min(texture.width - 1, maxX + 10);
                maxY = Math.Min(texture.height - 1, maxY + 10);
                float h = .220f;
                float w = h * 1520f * (maxX - minX + 1f) / (maxY - minY + 1f) / 2688f;
                var sketch = Rect(
                    "SupplySketch" + i,
                    layer,
                    x + (ColumnWidth - w) * .5f,
                    .389f,
                    w,
                    h
                )
                    .gameObject.AddComponent<RawImage>();
                sketch.texture = texture;
                sketch.uvRect = new UnityEngine.Rect(
                    minX / (float)texture.width,
                    minY / (float)texture.height,
                    (maxX - minX + 1f) / texture.width,
                    (maxY - minY + 1f) / texture.height
                );
                sketch.color = Color.white;
                sketch.raycastTarget = false;
                string action = i == 0 ? "RELOAD FLASHLIGHT" : "USE ITEM";
                if (ko)
                {
                    action = i == 0 ? "손전등 배터리 교체" : "아이템 사용";
                }
                var actionLabel = Text(
                    layer,
                    "SupplyAction" + i,
                    action,
                    font,
                    x,
                    .642f,
                    ColumnWidth,
                    .039f,
                    31,
                    _ink,
                    TextAlignmentOptions.MidlineLeft
                );
                float textWidth = ColumnWidth - .060f;
                const float KeyWidth = .028f,
                    Gap = .011f;
                float keyX = x + (ColumnWidth - KeyWidth - Gap - textWidth) * .5f;
                var labelRect = actionLabel.rectTransform;
                labelRect.anchorMin = new Vector2(keyX + KeyWidth + Gap, 1f - .642f - .039f);
                labelRect.anchorMax = new Vector2(keyX + KeyWidth + Gap + textWidth, 1f - .642f);
                labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
                PencilBox(layer, "SupplyKey" + i, keyX, .642f, KeyWidth, .039f, 510 + i, 1.6f);
                var keyLabel = Text(
                    layer,
                    "SupplyKeyLabel" + i,
                    i == 0 ? "R" : "E",
                    font,
                    keyX,
                    .642f,
                    KeyWidth,
                    .039f,
                    34,
                    _ink,
                    TextAlignmentOptions.Center
                );
                keyLabel
                    .gameObject.AddComponent<DossierSupplyKey>()
                    .Initialize(i == 0 ? GameKeyAction.FlashlightReload : GameKeyAction.ItemUse);
                Text(
                    layer,
                    "SupplyInstruction" + i,
                    instructions[i],
                    font,
                    x,
                    .704f,
                    ColumnWidth,
                    .035f,
                    ko ? 33 : 29,
                    _ink,
                    TextAlignmentOptions.Center
                );
                Text(
                    layer,
                    "SupplyEffect" + i,
                    effects[i],
                    font,
                    x,
                    .746f,
                    ColumnWidth,
                    .035f,
                    ko ? 36 : 29,
                    _ink,
                    TextAlignmentOptions.Center
                );
                Text(
                    layer,
                    "SupplyLimit" + i,
                    limits[i],
                    font,
                    x,
                    .791f,
                    ColumnWidth,
                    .030f,
                    ko ? 27 : 26,
                    i == 1 ? _red : _ink,
                    TextAlignmentOptions.Center
                );
                rendered.Add(
                    titles[i] + "\n" + instructions[i] + "\n" + effects[i] + "\n" + limits[i]
                );
            }
            var pickupHint = Text(
                layer,
                "SupplyPickupHint",
                ko ? "" : "",
                font,
                .330f,
                .274f,
                .520f,
                .030f,
                ko ? 27 : 25,
                _ink,
                TextAlignmentOptions.Center
            );
            pickupHint
                .gameObject.AddComponent<DossierSupplyKey>()
                .Initialize(
                    null,
                    ko
                        ? "[{0}]로 줍기  ·  1–4로 아이템 칸 선택"
                        : "[{0}]: PICK UP  ·  1–4: SELECT AN ITEM SLOT"
                );
            Canvas.ForceUpdateCanvases();
            var firstSketch = (RectTransform)layer.Find("SupplySketch0");
            var secondSketch = (RectTransform)layer.Find("SupplySketch1");
            Check(
                Mathf.Abs(firstSketch.anchorMin.y - secondSketch.anchorMin.y) < .0001f
                    && Mathf.Abs(firstSketch.anchorMax.y - secondSketch.anchorMax.y) < .0001f,
                locale + " both item drawings share the same visible top and bottom"
            );
        }

        static void PencilLine(
            Transform layer,
            string name,
            Vector2 from,
            Vector2 to,
            float weight = 1.2f,
            int seed = 0
        )
        {
            var start = new Vector2(from.x * 2688f, from.y * 1520f);
            var end = new Vector2(to.x * 2688f, to.y * 1520f);
            var normal = new Vector2(-(end - start).y, (end - start).x).normalized;
            var bend =
                Vector2.Lerp(start, end, .52f)
                + normal * Mathf.Sin(seed * 2.13f + from.x * 70) * 1.1f;
            var points = new[] { start, bend, end };
            for (int i = 0; i < 2; i++)
            {
                Vector2 delta = points[i + 1] - points[i];
                var rect = Rect(name + i, layer, points[i].x / 2688f, points[i].y / 1520f, 0, 0);
                rect.pivot = new Vector2(0, .5f);
                rect.sizeDelta = new Vector2(delta.magnitude, weight);
                rect.localRotation = Quaternion.Euler(
                    0,
                    0,
                    -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg
                );
                var line = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
                line.color = new Color(.12f, .115f, .10f, .66f);
                line.raycastTarget = false;
            }
        }

        static void PencilBox(
            Transform layer,
            string name,
            float x,
            float y,
            float w,
            float h,
            int seed = 0,
            float weight = 1.2f
        )
        {
            PencilLine(layer, name + "T", new Vector2(x, y), new Vector2(x + w, y), weight, seed);
            PencilLine(
                layer,
                name + "R",
                new Vector2(x + w, y),
                new Vector2(x + w, y + h),
                weight,
                seed + 1
            );
            PencilLine(
                layer,
                name + "B",
                new Vector2(x + w, y + h),
                new Vector2(x, y + h),
                weight,
                seed + 2
            );
            PencilLine(
                layer,
                name + "L",
                new Vector2(x, y + h),
                new Vector2(x, y),
                weight,
                seed + 3
            );
        }
    }
}
