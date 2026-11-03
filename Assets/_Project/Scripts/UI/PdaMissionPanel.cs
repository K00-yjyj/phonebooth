using System.Collections.Generic;
using FactoryEscape.Missions;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.UI
{
    public sealed class PdaMissionPanel : MonoBehaviour
    {
        [SerializeField]
        private TMP_Text _progress;

        [SerializeField]
        private TMP_Text _total;

        [SerializeField]
        private TMP_Text _viewedFloor;

        [SerializeField]
        private RectTransform _rowsRoot;

        [SerializeField]
        private PdaMissionRow _rowTemplate;

        [SerializeField]
        private GameObject _empty;

        [SerializeField]
        private Transform _segmentRoot;

        [SerializeField]
        private UnityEngine.UI.Image _segmentTemplate;

        private readonly List<PdaMissionRow> _rows = new();
        private readonly List<UnityEngine.UI.Image> _segments = new();
        private Locale _locale;
        private int _completed = -1;
        private int _target = -1;
        private int _placed = -1;
        private int _floor = -1;
        private bool _unlocked;

        public void Render(IReadOnlyList<PdaMissionEntry> missions, int floor)
        {
            var director = MissionDirector.Instance;
            int completed = director != null ? director.Completed : 0;
            int target = director != null ? director.Target : 0;
            int placed = director != null ? director.Placed : 0;
            bool unlocked = director != null && director.GoalReached;
            var locale = LocalizationSettings.SelectedLocale;
            if (
                _completed != completed
                || _target != target
                || _placed != placed
                || _unlocked != unlocked
                || _floor != floor
                || _locale != locale
            )
            {
                _completed = completed;
                _target = target;
                _placed = placed;
                _unlocked = unlocked;
                _floor = floor;
                _locale = locale;
                string key = "pdaMissionProgress";
                if (unlocked)
                {
                    key = "pdaMissionEscapeReady";
                }
                else if (target == 0)
                {
                    key = "pdaMissionPreparing";
                }
                _progress.text = string.Format(PdaMissionRow.Text(key), completed, target);
                _total.gameObject.SetActive(floor < 0);
                _total.text = string.Format(PdaMissionRow.Text("pdaMissionTotal"), placed);
                _viewedFloor.gameObject.SetActive(floor >= 0);
                if (floor >= 0)
                {
                    _viewedFloor.text = string.Format(
                        PdaMissionRow.Text("pdaMissionFloor"),
                        floor + 1
                    );
                }
            }

            while (_segments.Count < target)
            {
                _segments.Add(Instantiate(_segmentTemplate, _segmentRoot));
            }
            for (int index = 0; index < _segments.Count; index++)
            {
                var segment = _segments[index];
                segment.gameObject.SetActive(index < target);
                segment.color =
                    index < completed
                        ? new Color(0.33f, 1f, 0.63f, 1f)
                        : new Color(0.06f, 0.3f, 0.16f, 1f);
            }

            int visible = missions.Count;
            while (_rows.Count < visible)
            {
                var row = Instantiate(_rowTemplate, _rowsRoot);
                row.name = "Mission" + (_rows.Count + 1);
                _rows.Add(row);
            }
            float width = _rowsRoot.rect.width;
            float height = ((RectTransform)_rowTemplate.transform).rect.height;
            for (int index = 0; index < _rows.Count; index++)
            {
                var row = _rows[index];
                row.gameObject.SetActive(index < visible);
                if (index >= visible)
                {
                    continue;
                }
                var rect = (RectTransform)row.transform;
                rect.anchoredPosition = new Vector2(0f, -index * height);
                rect.sizeDelta = new Vector2(width, height);
                row.Show(missions[index]);
            }
            _empty.SetActive(missions.Count == 0);
        }
    }
}
