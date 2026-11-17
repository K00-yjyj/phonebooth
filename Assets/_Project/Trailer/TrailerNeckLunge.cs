using System;
using System.Reflection;
using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // LongNeck 능력 컷용. TrailerMonster와 같은 오브젝트에 붙여 Lunge At에 Target 쪽으로 목을 뻗는다.
    // 머리 메시 떼기·목 통 만들기·뻗는 궤적은 게임 MonsterNeckLunge를 그대로 쓴다. 복사본에 꺼진 채 남긴
    // 그 스크립트에 대상·시작 시각만 넣고, 꺼져 있어 돌지 않는 LateUpdate를 대신 부른다.
    // 게임 스크립트의 비공개 이름을 쓰므로 이름이 바뀌면 컷 시작 때 오류로 알린다.
    [RequireComponent(typeof(TrailerMonster))]
    public sealed class TrailerNeckLunge : MonoBehaviour
    {
        public static readonly Type KeptScript = typeof(MonsterNeckLunge);

        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly int _attackKindId = Animator.StringToHash("AttackKind");

        // 게임은 대상 발밑에서 머리 높이를 노린다. 카메라 아래 바닥 자리에 둔 빈 오브젝트를 넣는다.
        [SerializeField]
        private Transform _target;

        // 컷이 켜진 뒤 목을 뻗기 시작하는 시각. TrailerMonster의 Attack At(상태 Attack)과 같게 둔다.
        [SerializeField, Min(0f)]
        private float _lungeAt = 1.5f;

        private TrailerMonster _monster;
        private MonsterNeckLunge _lunge;
        private MethodInfo _lateUpdate;
        private MethodInfo _cancel;
        private float _enabledAt;
        private bool _started;

        private void OnEnable()
        {
            _enabledAt = Time.time;
            _started = false;
            _monster = GetComponent<TrailerMonster>();
        }

        private void OnDisable()
        {
            if (_lunge != null)
            {
                _cancel.Invoke(_lunge, null);
            }
        }

        private void LateUpdate()
        {
            if (_lunge == null && !Bind())
            {
                return;
            }

            if (!_started && Time.time - _enabledAt >= _lungeAt)
            {
                _started = true;
                _monster.Animator.SetInteger(_attackKindId, 1);
                Set("_target", _target);
                Set("_aim", _target.position);
                Set("_startedAt", Time.time);
            }

            _lateUpdate.Invoke(_lunge, null);
        }

        private bool Bind()
        {
            if (_monster.Animator == null)
            {
                return false;
            }

            _lunge = GetComponentInChildren<MonsterNeckLunge>(true);
            _lateUpdate = typeof(MonsterNeckLunge).GetMethod("LateUpdate", Private);
            _cancel = typeof(MonsterNeckLunge).GetMethod(nameof(MonsterNeckLunge.Cancel));
            if (_lunge == null || _lateUpdate == null)
            {
                Debug.LogError("[Trailer] 괴물에서 목 뻗기(MonsterNeckLunge)를 찾지 못했습니다.");
                enabled = false;
                return false;
            }

            return true;
        }

        private void Set(string field, object value)
        {
            var info = typeof(MonsterNeckLunge).GetField(field, Private);
            if (info == null)
            {
                Debug.LogError(
                    $"[Trailer] MonsterNeckLunge.{field}가 없어 목 뻗기를 재생하지 못합니다."
                );
                enabled = false;
                return;
            }

            info.SetValue(_lunge, value);
        }
    }
}
