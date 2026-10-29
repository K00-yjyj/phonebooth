using TMPro;
using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class RepairProgressDisplay : MonoBehaviour
    {
        [SerializeField]
        private RepairMission _mission;

        [SerializeField]
        private Transform[] _cores;

        [SerializeField]
        private TMP_Text _percent;
        private float _shown;
        private int _lastPercent = -1;
        private bool _initialized;

        private void Update()
        {
            if (!_mission.IsSpawned)
            {
                _initialized = false;
                return;
            }
            _shown = _initialized
                ? Mathf.MoveTowards(_shown, _mission.Progress, Time.deltaTime * .8f)
                : _mission.Progress;
            _initialized = true;
            foreach (var core in _cores)
            {
                core.localScale = new Vector3(1f, Mathf.Max(.001f, _shown), 1f);
            }
            int percent = Mathf.RoundToInt(_shown * 100f);
            if (percent != _lastPercent)
            {
                _percent.text = percent + "%";
                _percent.color = percent == 100 ? Color.green : new Color(1f, .23f, .05f);
                _lastPercent = percent;
            }
        }
    }
}
