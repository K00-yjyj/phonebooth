using UnityEngine;

namespace PhoneBooth.MapGeneration
{
    public sealed class PrototypeMapDebugOverlay : MonoBehaviour
    {
        [SerializeField]
        private ProceduralFactoryGenerator _generator;

        [SerializeField]
        private bool _showOverlay;

        private GUIStyle _style;

        private void Awake()
        {
            if (_generator == null)
            {
                _generator = FindFirstObjectByType<ProceduralFactoryGenerator>();
            }
        }

        private void Update()
        {
            if (_generator == null)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                _generator.GenerateMap();
            }

            if (Input.GetKeyDown(KeyCode.N))
            {
                _generator.GenerateNextSeed();
            }

            if (Input.GetKeyDown(KeyCode.F3))
            {
                _showOverlay = !_showOverlay;
            }
        }

        private void OnGUI()
        {
            if (_generator == null || !_showOverlay)
            {
                return;
            }

            _style ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 12,
                normal = { textColor = Color.white },
            };

            string signature =
                _generator.CurrentSnapshot == null
                    ? "-"
                    : _generator.CurrentSnapshot.BuildSignature();
            if (signature.Length > 72)
            {
                signature = signature.Substring(0, 69) + "...";
            }

            string text =
                $"PHONE BOOTH 절차 맵 PoC\nSeed: {_generator.Seed} / Rooms: {_generator.RoomCount}\n"
                + $"{_generator.LastResult}\nR: 같은 Seed 재생성 / N: 다음 Seed\nWASD + Mouse, ESC: 커서 해제\n"
                + $"Signature: {signature}";
            GUI.Box(new Rect(12f, 12f, Mathf.Min(Screen.width - 24f, 660f), 118f), text, _style);
        }
    }
}
