using System.Collections.Generic;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // FacilityStalker에게 미행당하는 사람에게만 들리는 신호. 서버는 표적의 클라이언트 ID만 보내고 소리는 그 피어에서만 낸다.
    // 늦은 발소리: 내 걸음보다 조금 늦게 비슷한 발소리가 들리고, 내가 멈추면 한 박자 늦게 그친다.
    // 숨소리: 괴물이 가까이 오면 낮은 숨소리가 커진다. 방향은 흐리게 섞어 정확한 위치를 알려 주지 않는다.
    [RequireComponent(typeof(MonsterStalker))]
    public sealed class StalkerCues : NetworkBehaviour
    {
        private const ulong NoTarget = ulong.MaxValue;
        private const float WalkStride = 1.6f;
        private const float RunStride = 2.2f;
        private const float EchoDistance = 6f;
        private const float EchoDirectionBlur = 50f;

        private readonly NetworkVariable<ulong> _stalkedClientId = new NetworkVariable<ulong>(
            NoTarget
        );

        [Header("늦은 발소리")]
        [SerializeField]
        private AudioClip[] _echoSteps;

        [SerializeField]
        private float _echoDelayMin = 0.3f;

        [SerializeField]
        private float _echoDelayMax = 0.5f;

        [SerializeField]
        private float _echoVolume = 0.55f;

        [Header("가까운 숨소리")]
        [SerializeField]
        private AudioClip _closeBreath;

        [SerializeField]
        private float _breathDistance = 5f;

        [SerializeField]
        private float _breathVolume = 1f;

        [SerializeField]
        private float _breathFade = 3f;

        private readonly List<float> _pendingEchoes = new List<float>();

        private MonsterStalker _stalker;
        private AudioSource _echoSource;
        private AudioSource _breathSource;
        private Transform _listener;
        private FirstPersonPlayerController _player;
        private Vector3 _lastPlayerPosition;
        private float _distanceSinceStep;
        private float _breathLevel;

        private void Awake()
        {
            _stalker = GetComponent<MonsterStalker>();
            _echoSource = CreateSource("StalkerEcho", null);
            _breathSource = CreateSource("StalkerBreath", transform);
            _breathSource.clip = _closeBreath;
            _breathSource.loop = true;
            _breathSource.volume = 0f;
            // 들리는 거리 안에서는 거리 감쇠 없이 최대 크기로 낸다.
            _breathSource.minDistance = _breathDistance;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                SyncTarget();
            }

            bool stalked = _stalkedClientId.Value == NetworkManager.LocalClientId;
            if (stalked && !FindLocalPlayer())
            {
                stalked = false;
            }

            UpdateEcho(stalked);
            UpdateBreath(stalked);
        }

        public override void OnDestroy()
        {
            if (_echoSource != null)
            {
                Destroy(_echoSource.gameObject);
            }

            base.OnDestroy();
        }

        private void SyncTarget()
        {
            ulong stalked = NoTarget;
            MonsterTarget target = _stalker.Target;
            if (target != null && target.TryGetComponent(out NetworkObject player))
            {
                stalked = player.OwnerClientId;
            }

            if (_stalkedClientId.Value != stalked)
            {
                _stalkedClientId.Value = stalked;
            }
        }

        private bool FindLocalPlayer()
        {
            if (_player != null)
            {
                return true;
            }

            NetworkObject playerObject = NetworkManager.LocalClient?.PlayerObject;
            if (playerObject == null || !playerObject.TryGetComponent(out _player))
            {
                return false;
            }

            _lastPlayerPosition = _player.transform.position;
            AudioListener listener = FindAnyObjectByType<AudioListener>();
            _listener = listener != null ? listener.transform : _player.transform;
            return true;
        }

        // 발소리 간격은 플레이어 소음 간격과 같게 잡는다. 웅크려 걸으면 괴물도 못 들으므로 메아리도 없다.
        private void UpdateEcho(bool stalked)
        {
            if (!stalked)
            {
                _pendingEchoes.Clear();
                _distanceSinceStep = 0f;
                return;
            }

            Vector3 position = _player.transform.position;
            Vector3 step = position - _lastPlayerPosition;
            _lastPlayerPosition = position;
            step.y = 0f;
            if (_player.IsMoving && !_player.IsCrouching && !_player.IsDead)
            {
                _distanceSinceStep += step.magnitude;
                float stride = _player.IsSprinting ? RunStride : WalkStride;
                if (_distanceSinceStep >= stride)
                {
                    _distanceSinceStep %= stride;
                    _pendingEchoes.Add(Time.time + Random.Range(_echoDelayMin, _echoDelayMax));
                }
            }
            else
            {
                _distanceSinceStep = 0f;
            }

            for (int i = _pendingEchoes.Count - 1; i >= 0; i--)
            {
                if (Time.time >= _pendingEchoes[i])
                {
                    _pendingEchoes.RemoveAt(i);
                    PlayEcho();
                }
            }
        }

        // 괴물 쪽 방향을 크게 흔든 자리에서 낸다. 뒤에서 따라오는 느낌만 주고 정확한 방향은 주지 않는다.
        private void PlayEcho()
        {
            if (_echoSteps == null || _echoSteps.Length == 0 || _listener == null)
            {
                return;
            }

            Vector3 toMonster = transform.position - _listener.position;
            toMonster.y = 0f;
            Vector3 direction =
                toMonster.sqrMagnitude > 0.01f ? toMonster.normalized : -_listener.forward;
            direction =
                Quaternion.Euler(0f, Random.Range(-EchoDirectionBlur, EchoDirectionBlur), 0f)
                * direction;
            float distance = Mathf.Min(toMonster.magnitude, EchoDistance);
            _echoSource.transform.position = _listener.position + direction * distance;

            AudioClip clip = _echoSteps[Random.Range(0, _echoSteps.Length)];
            _echoSource.pitch = Random.Range(0.72f, 0.84f);
            _echoSource.PlayOneShot(clip, _echoVolume * GameSettings.Current.EffectsVolume);
        }

        private void UpdateBreath(bool stalked)
        {
            if (_closeBreath == null)
            {
                return;
            }

            bool close =
                stalked
                && Vector3.Distance(transform.position, _player.transform.position)
                    <= _breathDistance;
            _breathLevel = Mathf.MoveTowards(
                _breathLevel,
                close ? 1f : 0f,
                _breathFade * Time.deltaTime
            );
            _breathSource.volume =
                _breathLevel * _breathVolume * GameSettings.Current.EffectsVolume;
            if (_breathLevel > 0f && !_breathSource.isPlaying)
            {
                _breathSource.Play();
            }
            else if (_breathLevel <= 0f && _breathSource.isPlaying)
            {
                _breathSource.Stop();
            }
        }

        // 메아리 소스는 괴물을 따라가지 않게 부모 없이 둔다. 숨소리는 괴물에 붙이되 반만 입체로 내 방향을 흐린다.
        private static AudioSource CreateSource(string name, Transform parent)
        {
            var sourceObject = new GameObject(name);
            if (parent != null)
            {
                sourceObject.transform.SetParent(parent, false);
            }

            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = parent != null ? 0.5f : 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = 12f;
            source.dopplerLevel = 0f;
            return source;
        }
    }
}
