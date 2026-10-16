using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Networking
{
    // NetworkManager를 한 번만 만들기 위한 첫 씬에서 메뉴 씬으로 넘어간다.
    public class Bootstrap : MonoBehaviour
    {
        [SerializeField]
        private string _firstSceneName = "MainMenu";

        private void Start()
        {
            SceneManager.LoadScene(_firstSceneName);
        }
    }
}
