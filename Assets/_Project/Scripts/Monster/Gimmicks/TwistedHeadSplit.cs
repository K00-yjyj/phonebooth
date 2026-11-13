using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    // TwistedHead의 5단계 기믹 "정찰 쌍둥이"(S15P31E107-590).
    // 순찰 중 가끔 멈춰 서서 보라색 번개·살점과 쌍둥이 비명 속에 둘로 갈라진다. 본체는 0.8배로 작아지고,
    // 옆에 같은 크기의 정찰 쌍둥이(TwistedHeadTwin)가 나타나 다른 방을 살피다 돌아와 합쳐진다.
    // 소환·합치기는 서버가 하고, 크기·효과·소리는 Rpc로 모든 피어가 맞춘다(본체 NetworkTransform은 크기를 보내지 않는다).
    // 괴물 AI는 고치지 않는다. 갈라지는 동안의 멈춤은 몸 정면에 거는 기존 응시(ReportSuspicion)로 한다.
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class TwistedHeadSplit : NetworkBehaviour
    {
        [SerializeField]
        private int _minStage = 5;

        // 순찰 중 다음 갈라지기까지의 간격(초) 범위.
        [SerializeField]
        private Vector2 _intervalSeconds = new Vector2(60f, 90f);

        [SerializeField]
        private float _scoutSeconds = 20f;

        // 갈라지는 연출 동안 본체가 멈춰 서 있는 시간.
        [SerializeField]
        private float _splitPauseSeconds = 1.2f;

        [SerializeField]
        private float _splitScale = 0.8f;

        [SerializeField]
        private float _effectHeight = 2.2f;

        [SerializeField]
        private NetworkObject _twinPrefab;

        [SerializeField]
        private Material _effectMaterial;

        [SerializeField]
        private AudioClip _splitClip;

        // 긴 원본 소리에서 갈라질 때 쓰는 구간(시작 초, 길이 초).
        [SerializeField]
        private Vector2 _splitSegment = new Vector2(0f, 2.5f);

        [SerializeField]
        private float _splitVolume = 1f;

        private MonsterBrain _brain;
        private TwistedHeadScream _scream;
        private TwistedHeadLookBack _lookBack;
        private AudioSource _source;
        private float _stopSoundTime = -1f;

        // 서버 전용.
        private TwistedHeadTwin _twin;
        private float _nextSplitTime;
        private float _pauseEnd;

        public bool IsSplit => _twin != null;

        private bool IsServerSide => IsServer || !IsSpawned;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _scream = GetComponent<TwistedHeadScream>();
            _lookBack = GetComponent<TwistedHeadLookBack>();
            _source = CreateSource();
            ScheduleNext();
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && _twin != null && _twin.IsSpawned)
            {
                _twin.NetworkObject.Despawn();
            }

            _twin = null;
        }

        private void Update()
        {
            if (_stopSoundTime >= 0f && Time.time >= _stopSoundTime)
            {
                _stopSoundTime = -1f;
                _source.Stop();
            }

            if (!IsServerSide || !_brain.enabled)
            {
                return;
            }

            if (Time.time < _pauseEnd)
            {
                _brain.ReportSuspicion(transform.position + transform.forward * 2f);
            }

            if (_twin != null)
            {
                if (_brain.State == MonsterState.Chase)
                {
                    _twin.Recall();
                }

                return;
            }

            if (!CanSplit())
            {
                // 추격·수색이 끝나 순찰로 돌아오자마자 갈라지지 않게, 순찰이 아닌 동안 남은 시간을 다시 채운다.
                // 머리 돌리기·비명은 잠깐이라 세지 않는다(10~20초마다 오는 머리 돌리기가 계속 미루면 영영 못 갈라진다).
                bool patrolling = _brain.State == MonsterState.Patrol && !_brain.IsInVent;
                if (!patrolling && Time.time > _nextSplitTime - _intervalSeconds.x)
                {
                    ScheduleNext();
                }

                return;
            }

            if (Time.time >= _nextSplitTime)
            {
                Split();
            }
        }

        private bool CanSplit()
        {
            bool busy =
                (_scream != null && _scream.IsScreaming)
                || (_lookBack != null && _lookBack.IsLooking);
            return _brain.Stage >= _minStage
                && _brain.State == MonsterState.Patrol
                && !_brain.IsInVent
                && !busy
                && _twinPrefab != null
                && IsSpawned;
        }

        private void ScheduleNext()
        {
            _nextSplitTime = Time.time + Random.Range(_intervalSeconds.x, _intervalSeconds.y);
        }

        // 테스트용: 플레이 중 Inspector에서 컴포넌트 우클릭으로 단계·간격과 상관없이 바로 갈라지게 한다(호스트 전용).
        [ContextMenu("Test Split")]
        private void TestSplit()
        {
            if (Application.isPlaying && IsServer && _twin == null && _twinPrefab != null)
            {
                Split();
            }
        }

        private void Split()
        {
            ScheduleNext();
            _pauseEnd = Time.time + _splitPauseSeconds;
            Vector3 side = transform.position + transform.right * 1.2f;
            if (NavMesh.SamplePosition(side, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                side = hit.position;
            }
            else
            {
                side = transform.position;
            }

            NetworkObject spawned = Instantiate(_twinPrefab, side, transform.rotation);
            spawned.Spawn(destroyWithScene: true);
            _twin = spawned.GetComponent<TwistedHeadTwin>();
            _twin.Begin(_brain, this, _scoutSeconds);
            Debug.Log("[TwistedHeadSplit] 정찰 쌍둥이로 갈라짐", this);
            SplitRpc(true, side);
        }

        // 쌍둥이가 돌아왔거나 길이 막혀 시간이 다 됐을 때 쌍둥이가 부른다(서버).
        public void MergeTwin(TwistedHeadTwin twin)
        {
            if (twin != _twin)
            {
                return;
            }

            Vector3 at = twin.transform.position;
            _twin = null;
            if (twin.IsSpawned)
            {
                twin.NetworkObject.Despawn();
            }

            Debug.Log("[TwistedHeadSplit] 정찰 쌍둥이가 돌아와 합쳐짐", this);
            SplitRpc(false, at);
            ScheduleNext();
        }

        // 갈라질 때는 소리까지, 합쳐질 때는 효과만 낸다. 효과는 본체와 쌍둥이 자리에 함께 터뜨린다.
        [Rpc(SendTo.Everyone)]
        private void SplitRpc(bool split, Vector3 twinPosition)
        {
            transform.localScale = Vector3.one * (split ? _splitScale : 1f);
            TwistedHeadSplitEffect.Play(transform.position, _effectHeight, _effectMaterial);
            if ((twinPosition - transform.position).sqrMagnitude > 0.25f)
            {
                TwistedHeadSplitEffect.Play(
                    twinPosition,
                    _effectHeight * _splitScale,
                    _effectMaterial
                );
            }

            if (split && _splitClip != null)
            {
                _source.clip = _splitClip;
                _source.volume = _splitVolume;
                _source.time = Mathf.Min(_splitSegment.x, _splitClip.length - 0.01f);
                _source.Play();
                _stopSoundTime = Time.time + _splitSegment.y;
            }
        }

        private AudioSource CreateSource()
        {
            var sourceObject = new GameObject("TwistedHeadSplitVoice");
            sourceObject.transform.SetParent(transform, false);
            sourceObject.transform.localPosition = Vector3.up * 1.8f;

            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.spatialize = true;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = 45f;
            source.dopplerLevel = 0f;
            sourceObject.AddComponent<FactoryEscape.Audio.AudioVolumeBinding>();
            return source;
        }
    }
}
