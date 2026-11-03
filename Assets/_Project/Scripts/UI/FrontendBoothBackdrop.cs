using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    public sealed class FrontendBoothBackdrop : MonoBehaviour
    {
        [SerializeField]
        private Camera _camera;

        [SerializeField]
        private RawImage _screen;

        [SerializeField]
        private Transform _door;

        [SerializeField]
        private Quaternion _openRotation;

        [SerializeField]
        private Transform _rotor;

        [SerializeField]
        private Renderer _lens;

        [SerializeField]
        private Light[] _lamps;

        [SerializeField]
        private Renderer[] _litSurfaces;

        [SerializeField]
        private AudioSource _doorSound;

        [SerializeField]
        private AudioSource _bell;

        private RenderTexture _target;
        private Quaternion _closedRotation;
        private MaterialPropertyBlock _lensBlock;
        private MaterialPropertyBlock _lampBlock;
        private float[] _lampIntensities;
        private Color[] _emissions;
        private int[] _emissionProperties;
        private float _age;
        private bool _started;
        private bool _ringing;
        private float _lampPower = -1f;
        private static readonly Color _amber = new Color(1f, .32f, .035f);

        private void Awake()
        {
            _closedRotation = _door.localRotation;
            _lensBlock = new MaterialPropertyBlock();
            _lampBlock = new MaterialPropertyBlock();
            _lampIntensities = new float[_lamps.Length];
            for (int i = 0; i < _lamps.Length; i++)
            {
                _lampIntensities[i] = _lamps[i].intensity;
            }
            _emissions = new Color[_litSurfaces.Length];
            _emissionProperties = new int[_litSurfaces.Length];
            for (int i = 0; i < _litSurfaces.Length; i++)
            {
                var material = _litSurfaces[i].sharedMaterial;
                _emissionProperties[i] = Shader.PropertyToID(
                    material.HasProperty("_EmissionColor") ? "_EmissionColor" : "emissiveFactor"
                );
                _emissions[i] = material.GetColor(_emissionProperties[i]);
            }
            SetRinging(false);
            ResizeTarget();
        }

        private void LateUpdate()
        {
            ResizeTarget();
            if (!FrontendBrandIntro.IsComplete)
            {
                return;
            }
            if (!_started)
            {
                _started = true;
                _doorSound.volume = GameSettings.Current.EffectsVolume * .45f;
                _doorSound.PlayDelayed(.35f);
            }
            _age += Time.unscaledDeltaTime;
            float swing = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_age - .35f) / 2.8f));
            _door.localRotation = Quaternion.Slerp(_closedRotation, _openRotation, swing);
            // Opening is a one-off; quiet lighting and bell cues alternate after it.
            float cycle = Mathf.Repeat(Mathf.Max(0f, _age - 4f), 20f);
            bool dark =
                (cycle > 2f && cycle < 2.16f)
                || (cycle > 2.68f && cycle < 3.05f)
                || (cycle > 15f && cycle < 15.27f);
            SetLampPower(dark ? .015f : 1f);
            bool ringing = cycle > 8f && cycle < 9.65f;
            if (ringing != _ringing)
            {
                SetRinging(ringing);
            }
            if (_ringing)
            {
                _bell.volume = GameSettings.Current.EffectsVolume * .24f;
                _rotor.localRotation = Quaternion.Euler(0f, _age * 720f % 360f, 0f);
                float facing = Vector3.Dot(
                    _rotor.forward,
                    (_camera.transform.position - _rotor.position).normalized
                );
                float sweep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, 1f, facing));
                _lensBlock.SetColor("_EmissionColor", _amber * Mathf.Lerp(.3f, 1.6f, sweep));
                _lens.SetPropertyBlock(_lensBlock);
            }
        }

        private void ResizeTarget()
        {
            var pixels = _screen.canvas.rootCanvas.pixelRect;
            int width = Mathf.Max(1, Mathf.RoundToInt(pixels.width));
            int height = Mathf.Max(1, Mathf.RoundToInt(pixels.height));
            if (_target != null && _target.width == width && _target.height == height)
            {
                return;
            }
            ReleaseTarget();
            _target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "PhoneboothMenuViewport",
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear,
            };
            _target.Create();
            _camera.targetTexture = _target;
            _camera.aspect = (float)width / height;
            _screen.texture = _target;
        }

        private void SetLampPower(float power)
        {
            if (Mathf.Approximately(_lampPower, power))
            {
                return;
            }
            _lampPower = power;
            for (int i = 0; i < _lamps.Length; i++)
            {
                _lamps[i].intensity = _lampIntensities[i] * power;
            }
            for (int i = 0; i < _litSurfaces.Length; i++)
            {
                _litSurfaces[i].GetPropertyBlock(_lampBlock);
                _lampBlock.SetColor(_emissionProperties[i], _emissions[i] * power);
                _litSurfaces[i].SetPropertyBlock(_lampBlock);
            }
        }

        private void SetRinging(bool ringing)
        {
            _ringing = ringing;
            _rotor.gameObject.SetActive(ringing);
            _lens.GetPropertyBlock(_lensBlock);
            _lensBlock.SetColor("_BaseColor", ringing ? _amber : new Color(.22f, .07f, .015f));
            _lensBlock.SetColor("_EmissionColor", ringing ? _amber * .3f : Color.black);
            _lens.SetPropertyBlock(_lensBlock);
            if (ringing)
            {
                _bell.time = .48f;
                _bell.Play();
            }
            else
            {
                _bell.Stop();
            }
        }

        private void ReleaseTarget()
        {
            if (_camera != null)
            {
                _camera.targetTexture = null;
            }
            if (_target != null)
            {
                _target.Release();
                Destroy(_target);
                _target = null;
            }
        }

        private void OnDestroy()
        {
            ReleaseTarget();
        }
    }
}
