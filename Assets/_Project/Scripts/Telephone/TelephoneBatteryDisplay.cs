using FactoryEscape.Missions;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.SmartFormat.PersistentVariables;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneBatteryDisplay : MonoBehaviour
    {
        [SerializeField]
        private TelephoneBooth _booth;

        [SerializeField]
        private GameObject _content;

        [SerializeField]
        private LocalizeStringEvent _remainingText;

        [SerializeField]
        private RectTransform _charge;

        private readonly IntVariable _remaining = new();
        private float _nextRefresh;

        private void Awake()
        {
            _remainingText.StringReference.Add("remaining", _remaining);
        }

        private void OnEnable()
        {
            _nextRefresh = 0f;
        }

        private void OnDisable()
        {
            _content.SetActive(false);
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextRefresh)
            {
                return;
            }
            _nextRefresh = Time.unscaledTime + 0.1f;
            var repair = TelephoneBatteryMission.ForBooth(_booth);
            if (repair == null)
            {
                _content.SetActive(false);
                return;
            }

            _remaining.Value = Mathf.Max(repair.RequiredBatteries - repair.InsertedBatteries, 0);
            _charge.localScale = new Vector3(
                (float)repair.InsertedBatteries / repair.RequiredBatteries,
                1f,
                1f
            );
            _content.SetActive(true);
        }
    }
}
