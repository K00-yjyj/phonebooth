using System.Collections;
using FactoryEscape.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 시작화면의 로그인 창. 사이트 계정(이메일·비밀번호)으로 로그인하거나 게스트로 들어간다.
    // 로그인 정보가 없을 때 MainMenuController가 띄우고, 메뉴의 계정 버튼으로도 연다. 외형은 참가 코드 창과 같다.
    public sealed class LoginPanel : MonoBehaviour
    {
        [SerializeField]
        private TMP_InputField _emailInput;

        [SerializeField]
        private TMP_InputField _passwordInput;

        [SerializeField]
        private Button _loginButton;

        [SerializeField]
        private Button _guestButton;

        // 확인 중·실패 안내가 같은 칸을 쓴다. 문구는 Frontend 표의 키로 고르고 언어가 바뀌면 다시 읽는다.
        [SerializeField]
        private TMP_Text _status;

        private string _statusKey;
        private bool _busy;

        private void OnEnable()
        {
            _emailInput.text = string.Empty;
            _passwordInput.text = string.Empty;
            SetStatus(null);
            SetBusy(false);
            _emailInput.ActivateInputField();
            GameSettings.Changed += RefreshStatus;
        }

        private void OnDisable()
        {
            GameSettings.Changed -= RefreshStatus;
            StopAllCoroutines();
            _busy = false;
        }

        public void Show()
        {
            if (TryGetComponent<FrontendPanelTransition>(out var transition))
            {
                transition.Show();
            }
            else
            {
                gameObject.SetActive(true);
            }
        }

        public void Hide()
        {
            if (TryGetComponent<FrontendPanelTransition>(out var transition))
            {
                transition.Hide();
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        public void OnLoginClicked()
        {
            if (_busy)
            {
                return;
            }

            string email = _emailInput.text.Trim();
            string password = _passwordInput.text;
            if (email.Length == 0)
            {
                _emailInput.ActivateInputField();
                return;
            }

            if (password.Length == 0)
            {
                _passwordInput.ActivateInputField();
                return;
            }

            StartCoroutine(Login(email, password));
        }

        // 비밀번호 칸에서 Enter.
        public void OnPasswordSubmitted()
        {
            OnLoginClicked();
        }

        public void OnGuestClicked()
        {
            if (_busy)
            {
                return;
            }

            PlayerAccount.ChooseGuest();
            Hide();
        }

        // 회원가입은 사이트에서만 한다.
        public void OnSignupClicked()
        {
            Application.OpenURL(PlayerAccount.SignupUrl);
        }

        private IEnumerator Login(string email, string password)
        {
            SetBusy(true);
            SetStatus("loginChecking");
            PlayerAccount.LoginResult result = PlayerAccount.LoginResult.NetworkError;
            yield return PlayerAccount.Login(email, password, value => result = value);
            SetBusy(false);

            switch (result)
            {
                case PlayerAccount.LoginResult.Success:
                    SetStatus(null);
                    Hide();
                    break;
                case PlayerAccount.LoginResult.WrongCredentials:
                    SetStatus("loginFailedCredentials");
                    _passwordInput.text = string.Empty;
                    _passwordInput.ActivateInputField();
                    break;
                case PlayerAccount.LoginResult.Timeout:
                    SetStatus("loginFailedTimeout");
                    break;
                default:
                    SetStatus("loginFailedNetwork");
                    break;
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _loginButton.interactable = !busy;
            _guestButton.interactable = !busy;
            _emailInput.interactable = !busy;
            _passwordInput.interactable = !busy;
        }

        private void SetStatus(string key)
        {
            _statusKey = key;
            _status.gameObject.SetActive(key != null);
            if (key != null)
            {
                _status.text = LocalizationSettings.StringDatabase.GetLocalizedString(
                    "Frontend",
                    key
                );
            }
        }

        private void RefreshStatus()
        {
            SetStatus(_statusKey);
        }
    }
}
