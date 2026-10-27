using UnityEngine;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneBeacon : MonoBehaviour
    {
        [SerializeField]
        private TelephoneBooth _booth;

        [SerializeField]
        private Transform _rotor;

        [SerializeField]
        private Renderer _lens;

        private MaterialPropertyBlock _lensBlock;
        private Camera _viewer;
        private bool _ringing;
        private static readonly Color _amber = new Color(1f, .32f, .035f);

        private void Awake()
        {
            _lensBlock = new MaterialPropertyBlock();
            SetRinging(false);
        }

        private void Update()
        {
            bool ringing = _booth.IsSpawned && _booth.State == BoothState.Ringing;
            if (ringing != _ringing)
            {
                SetRinging(ringing);
            }
            if (ringing)
            {
                // Every peer derives the sweep from the same network clock.
                float angle = (float)(_booth.NetworkManager.ServerTime.Time * 720d % 360d);
                _rotor.localRotation = Quaternion.Euler(0f, angle, 0f);
                UpdateLensGlow();
            }
        }

        private void UpdateLensGlow()
        {
            if (_viewer == null || !_viewer.isActiveAndEnabled)
            {
                _viewer = Camera.main;
                if (_viewer == null)
                {
                    var player = _booth.NetworkManager.LocalClient?.PlayerObject;
                    if (player != null)
                    {
                        _viewer = player.GetComponentInChildren<Camera>();
                    }
                }
            }
            float facing =
                _viewer != null
                    ? Vector3.Dot(
                        _rotor.forward,
                        (_viewer.transform.position - _rotor.position).normalized
                    )
                    : 0f;
            // The rotating reflector brightens the lens only as it faces this viewer.
            float sweep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 1f, facing));
            _lensBlock.SetColor("_EmissionColor", _amber * Mathf.Lerp(.3f, 1.6f, sweep));
            _lens.SetPropertyBlock(_lensBlock);
        }

        private void SetRinging(bool ringing)
        {
            _ringing = ringing;
            _rotor.gameObject.SetActive(ringing);
            _lens.GetPropertyBlock(_lensBlock);
            _lensBlock.SetColor("_BaseColor", ringing ? _amber : new Color(.22f, .07f, .015f));
            _lensBlock.SetColor("_EmissionColor", ringing ? _amber * .3f : Color.black);
            _lens.SetPropertyBlock(_lensBlock);
        }

        private void OnDisable()
        {
            if (_lensBlock != null)
            {
                SetRinging(false);
            }
        }
    }
}
