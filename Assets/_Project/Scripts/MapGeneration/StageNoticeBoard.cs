using System.Collections.Generic;
using FactoryEscape.Missions;
using FactoryEscape.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.MapGeneration
{
    // 출발 엘리베이터 벽에 붙은 작업 안내문. TempMapGenerator가 시작 엘리베이터 방에 붙인다.
    // 이번 단계에 새로 풀린 미션(MissionSettings.Entry.MinStage == 단계)만 아이콘·이름·한 줄 힌트로 보여 준다.
    // 새로 풀린 미션이 없는 단계에는 숨긴다. 단계는 MissionDirector가 동기화하므로 모든 피어에서 같다.
    // 월드 UI라 조명과 상관없이 읽힌다(정전 맵에서도 보인다).
    public sealed class StageNoticeBoard : MonoBehaviour
    {
        private const string Table = "Frontend";

        // 엘리베이터 방(6x6m, 문은 +Z) 왼쪽 벽 바로 앞(벽 겉면 x: 공장 0.04m, 오피스 0.07m). 탄 사람 눈높이.
        private static readonly Vector3 _localPosition = new Vector3(0.09f, 1.55f, 3.9f);
        private static readonly Quaternion _localRotation = Quaternion.Euler(0f, -90f, 0f);

        // 캔버스 1단위 = 1mm.
        private const float Width = 1100f;
        private const float HeaderHeight = 130f;
        private const float RowHeight = 250f;
        private const float Padding = 40f;

        // 월드 UI는 조명을 받지 않아 밝은 색이면 벽에서 떠 보인다. 누렇게 바랜 어두운 종이색으로 벽 밝기에 맞춘다.
        private static readonly Color _paper = new Color(0.4f, 0.36f, 0.28f);
        private static readonly Color _ink = new Color(0.07f, 0.06f, 0.05f);
        private static readonly Color _faintInk = new Color(0.12f, 0.1f, 0.08f);

        private Canvas _canvas;
        private int _shownStage;
        private Locale _shownLocale;

        private void Update()
        {
            var director = MissionDirector.Instance;
            if (director == null || !director.IsSpawned || director.Settings == null)
            {
                return;
            }

            var locale = LocalizationSettings.SelectedLocale;
            if (director.Difficulty == _shownStage && locale == _shownLocale)
            {
                return;
            }

            _shownStage = director.Difficulty;
            _shownLocale = locale;
            Rebuild(director.Settings, _shownStage);
        }

        private void Rebuild(MissionSettings settings, int stage)
        {
            if (_canvas != null)
            {
                Destroy(_canvas.gameObject);
                _canvas = null;
            }

            var kinds = new List<PdaMissionKind>();
            foreach (var entry in settings.Missions)
            {
                if (
                    entry != null
                    && entry.Prefab != null
                    && entry.Weight > 0f
                    && entry.MinStage == stage
                    && entry.Prefab.TryGetComponent<Mission>(out var mission)
                )
                {
                    var kind = KindOf(mission);
                    if (kind != PdaMissionKind.Other && !kinds.Contains(kind))
                    {
                        kinds.Add(kind);
                    }
                }
            }

            if (kinds.Count == 0)
            {
                return;
            }

            float height = Padding * 2f + HeaderHeight + RowHeight * kinds.Count;
            var canvasObject = new GameObject("StageNotice", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.transform.localPosition = _localPosition;
            canvasObject.transform.localRotation = _localRotation;
            canvasObject.transform.localScale = Vector3.one * 0.001f;
            _canvas = canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(Width, height);

            var paper = canvasObject.AddComponent<Image>();
            paper.color = _paper;
            paper.raycastTarget = false;

            string title = Text(stage <= 1 ? "noticeTitleFirst" : "noticeTitle");
            AddText(
                canvasObject.transform,
                title,
                80f,
                FontStyles.Bold,
                _ink,
                new Vector2(Padding, -Padding),
                new Vector2(Width - Padding * 2f, HeaderHeight)
            );

            for (int i = 0; i < kinds.Count; i++)
            {
                float top = -Padding - HeaderHeight - RowHeight * i;
                var icon = new GameObject(
                    "Icon",
                    typeof(RectTransform)
                ).AddComponent<PdaMissionIcon>();
                icon.raycastTarget = false;
                Place(
                    icon.rectTransform,
                    canvasObject.transform,
                    new Vector2(Padding, top),
                    new Vector2(RowHeight - 40f, RowHeight - 40f)
                );
                icon.Show(kinds[i], false);

                float textLeft = Padding + RowHeight;
                float textWidth = Width - textLeft - Padding;
                AddText(
                    canvasObject.transform,
                    Text(PdaMissionMarker.TitleKey(kinds[i])),
                    62f,
                    FontStyles.Bold,
                    _ink,
                    new Vector2(textLeft, top),
                    new Vector2(textWidth, 80f)
                );
                AddText(
                    canvasObject.transform,
                    Text("noticeMission" + kinds[i]),
                    48f,
                    FontStyles.Normal,
                    _faintInk,
                    new Vector2(textLeft, top - 82f),
                    new Vector2(textWidth, RowHeight - 90f)
                );
            }
        }

        // PdaMissionMarker와 같은 분류. 배치 전 프리팹에는 위치·층이 없어 마커를 만들 수 없다.
        private static PdaMissionKind KindOf(Mission mission) =>
            mission switch
            {
                RepairMission => PdaMissionKind.Repair,
                ValveMission => PdaMissionKind.Valve,
                SecurityCodeMission => PdaMissionKind.SecurityCode,
                GeneratorMission => PdaMissionKind.Generator,
                GlassMazeMission => PdaMissionKind.GlassMaze,
                SwitchboardMission => PdaMissionKind.Switchboard,
                TelephoneBatteryMission => PdaMissionKind.TelephoneBattery,
                _ => PdaMissionKind.Other,
            };

        private static void AddText(
            Transform parent,
            string value,
            float size,
            FontStyles style,
            Color color,
            Vector2 topLeft,
            Vector2 box
        )
        {
            var label = new GameObject(
                "Text",
                typeof(RectTransform)
            ).AddComponent<TextMeshProUGUI>();
            label.text = value;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            label.gameObject.AddComponent<LocalizedFontBinding>();
            Place(label.rectTransform, parent, topLeft, box);
        }

        private static void Place(
            RectTransform rect,
            Transform parent,
            Vector2 topLeft,
            Vector2 size
        )
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = topLeft;
            rect.sizeDelta = size;
        }

        private static string Text(string key) =>
            LocalizationSettings.StringDatabase.GetLocalizedString(Table, key);
    }
}
