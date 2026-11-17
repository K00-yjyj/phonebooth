using System;
using System.Collections.Generic;
using UnityEngine;

namespace FactoryEscape.UI
{
    // Resources/ControlActions에 두면 설정 화면이 자동으로 키 변경 항목을 만든다.
    [CreateAssetMenu(menuName = "Factory Escape/Key Action")]
    public sealed class GameKeyAction : ScriptableObject
    {
        public const string ItemUse = "item.use";
        public const string FlashlightToggle = "flashlight.toggle";
        public const string FlashlightReload = "flashlight.reload";
        public const string PdaToggle = "pda.toggle";
        public const string SpectatorPrevious = "spectator.previous";
        public const string SpectatorNext = "spectator.next";
        public const string SpectatorMonster = "spectator.monster";

        [SerializeField, Tooltip("저장에 쓰는 고유 ID. 배포 후에는 바꾸지 않는다.")]
        private string _id;

        [SerializeField]
        private KeyCode _defaultKey = KeyCode.G;

        [SerializeField, Tooltip("Frontend 한영 테이블의 설정 항목 이름")]
        private string _settingsEntry;

        [
            SerializeField,
            Tooltip("필수: Frontend 한영 동작 이름 키. 키와 누르기 설명은 자동으로 붙는다.")
        ]
        private string _actionEntry;

        [SerializeField]
        private InteractionInputMode _inputMode;

        [SerializeField, Tooltip("사망자 관전 전용 키는 생존 중 조작과 같은 키를 쓸 수 있다.")]
        private bool _spectatorOnly;

        // 외부 관전자(S15P31E107-617)는 캐릭터도 사망자 관전도 없으므로 두 쪽 키와 겹쳐도 된다.
        // 자유 카메라가 작업자 이동 키(WASD·달리기·앉기)를 함께 읽으므로 그 키와만 따로 충돌을 검사한다.
        [SerializeField, Tooltip("외부 관전자 전용 키. 작업자·사망자 관전 키와 겹쳐도 된다.")]
        private bool _observerOnly;

        private static GameKeyAction[] _all;

        public string Id => _id;
        public KeyCode DefaultKey => _defaultKey;
        public string SettingsEntry => _settingsEntry;
        public bool SpectatorOnly => _spectatorOnly;
        public bool ObserverOnly => _observerOnly;
        public InteractionInstruction Instruction => new(_actionEntry, _inputMode);

        public static IReadOnlyList<GameKeyAction> All
        {
            get
            {
                if (_all == null)
                {
                    var actions = Resources.LoadAll<GameKeyAction>("ControlActions");
                    Array.Sort(actions, (a, b) => string.CompareOrdinal(a.Id, b.Id));
                    var unique = new List<GameKeyAction>();
                    var ids = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var action in actions)
                    {
                        if (
                            string.IsNullOrWhiteSpace(action.Id)
                            || !action.Instruction.IsValid
                            || !ids.Add(action.Id)
                        )
                        {
                            Debug.LogError(
                                "Key Action requires a unique ID and a localized action name.",
                                action
                            );
                            continue;
                        }

                        unique.Add(action);
                    }

                    _all = unique.ToArray();
                }

                return _all;
            }
        }

        public static GameKeyAction Find(string id)
        {
            foreach (var action in All)
            {
                if (action.Id == id)
                {
                    return action;
                }
            }

            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _all = null;
        }
    }
}
