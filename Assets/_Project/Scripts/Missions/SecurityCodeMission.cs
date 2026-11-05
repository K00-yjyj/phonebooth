using FactoryEscape.Player;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace FactoryEscape.Missions
{
    // 보안 코드 입력(정보 교환형, InfoExchangeMission). 다른 층의 정보 단말기에 4자리 코드가 뜨고 주기적으로 바뀐다.
    // 키패드 쪽에서 숫자를 누르고 입력 버튼을 누른다. 맞으면 완료, 틀리면 경보 소음과 잠깐 조작 불가.
    // 키패드 쪽은 코드를 모르고, 바뀔 때 딸깍·램프만 준다.
    public sealed class SecurityCodeMission : InfoExchangeMission
    {
        public const int CodeLength = 4;

        private const int MinCode = 1000;
        private const int MaxCode = 9999;

        [SerializeField]
        private TMP_Text _display;

        private readonly NetworkVariable<int> _code = new NetworkVariable<int>();
        private readonly NetworkVariable<FixedString32Bytes> _input =
            new NetworkVariable<FixedString32Bytes>();

        public int Code => _code.Value;
        public string EnteredCode => _input.Value.ToString();
        public override string InfoText => _code.Value.ToString();

        public bool CanUse(FirstPersonPlayerController player)
        {
            return CanUseBase(player);
        }

        public void Use(FirstPersonPlayerController player, KeypadButton.Key key, int digit)
        {
            if (!CanUse(player))
            {
                return;
            }

            PressRpc(key, (byte)digit);
        }

        [Rpc(SendTo.Server)]
        private void PressRpc(KeypadButton.Key key, byte digit, RpcParams rpcParams = default)
        {
            if (
                IsCompleted
                || IsLocked
                || !IsPlayerInRange(rpcParams.Receive.SenderClientId, UseDistance, UseHeight)
            )
            {
                return;
            }

            Credit(rpcParams.Receive.SenderClientId);
            string input = _input.Value.ToString();
            switch (key)
            {
                case KeypadButton.Key.Digit:
                    if (input.Length < CodeLength && digit <= 9)
                    {
                        _input.Value = input + digit;
                        ReportWork(rpcParams.Receive.SenderClientId, "key", input.Length + 1);
                    }

                    break;
                case KeypadButton.Key.Clear:
                    _input.Value = default;
                    ReportWork(rpcParams.Receive.SenderClientId, "clear", input.Length);
                    break;
                case KeypadButton.Key.Enter:
                    // 덜 누른 채 입력하면 실수로 보고 벌하지 않는다.
                    if (input.Length < CodeLength)
                    {
                        return;
                    }

                    _input.Value = default;
                    bool correct = input == _code.Value.ToString();
                    ReportWork(rpcParams.Receive.SenderClientId, "enter", correct ? 1 : 0);
                    if (correct)
                    {
                        Complete();
                        return;
                    }

                    Fail();
                    break;
            }
        }

        protected override void ChangeInfo()
        {
            int previous = _code.Value;
            int next = Random.Range(MinCode, MaxCode + 1);
            while (next == previous)
            {
                next = Random.Range(MinCode, MaxCode + 1);
            }

            _code.Value = next;
        }

        protected override void OnUpdate()
        {
            if (IsCompleted)
            {
                _display.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "deviceComplete"
                );
                _display.color = Color.green;
            }
            else if (IsLocked)
            {
                _display.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    "deviceError"
                );
                _display.color = Color.red;
            }
            else
            {
                _display.text = EnteredCode.PadRight(CodeLength, '_');
                _display.color = new Color(1f, .23f, .05f);
            }
        }
    }
}
