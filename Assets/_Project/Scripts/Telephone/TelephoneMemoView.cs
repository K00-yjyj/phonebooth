using System.Text;
using FactoryEscape.Missions;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneMemoView : MonoBehaviour
    {
        [SerializeField]
        private RectTransform _mapTab;

        [SerializeField]
        private RectTransform _memoTab;

        [SerializeField]
        private GameObject _content;

        [SerializeField]
        private TMP_Text _text;
        private TelephoneBooth _phone;
        private Camera _camera;
        public bool IsOpen => _content.activeSelf;

        public void OpenPhone(TelephoneBooth phone, Camera camera)
        {
            _phone = phone;
            _camera = camera;
            _content.SetActive(false);
            _text.text = string.Empty;
            gameObject.SetActive(true);
        }

        public void ClosePhone()
        {
            _text.text = string.Empty;
            _content.SetActive(false);
            gameObject.SetActive(false);
        }

        public bool HandleInput()
        {
            if (!Input.GetMouseButtonDown(0))
            {
                return IsOpen;
            }
            if (
                RectTransformUtility.RectangleContainsScreenPoint(
                    _mapTab,
                    Input.mousePosition,
                    _camera
                )
            )
            {
                _content.SetActive(false);
                return true;
            }
            if (
                RectTransformUtility.RectangleContainsScreenPoint(
                    _memoTab,
                    Input.mousePosition,
                    _camera
                )
            )
            {
                _content.SetActive(true);
                _text.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "serviceNoteMissing"
                );
                foreach (var note in SwitchboardNote.All)
                {
                    if (note.Collected && note.BelongsTo(_phone))
                    {
                        note.RequestRead();
                    }
                }
                return true;
            }
            return IsOpen;
        }

        public void ShowNote(int code, int side, int floor)
        {
            if (!IsOpen)
            {
                return;
            }
            var text = new StringBuilder();
            text.Append(
                LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "serviceNoteTitle"
                )
            );
            text.Append($"  {floor + 1}F / {(side == 0 ? "A" : "B")}\n\n");
            for (int wire = 0; wire < 4; wire++)
            {
                text.Append(
                    LocalizationSettings.StringDatabase.GetLocalizedString(
                        "Frontend",
                        "wireShape" + wire
                    )
                );
                text.Append($"     →     {(code >> (wire * 3)) & 7}\n");
            }
            text.Append("\n");
            text.Append(
                LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "serviceNoteOnlyHere"
                )
            );
            _text.text = text.ToString();
        }
    }
}
