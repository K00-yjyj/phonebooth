using System;
using System.Collections;
using FactoryEscape.Networking;
using FactoryEscape.UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Trailer
{
    // 03 계약서 컷(Trailer/Trailer03_Contract.unity)용. Gameplay 촬영 씬과 따로 돈다.
    // 실제 Bootstrap → 로컬 호스트 → Lobby를 열고, 계약서에 팀원 이름을 채운 뒤
    // 도장을 차례로 찍고 작업 시작(서류철이 내려가는 출발 연출)까지 보여 준다.
    // 팀원은 호스트 로스터에만 넣는 가짜 줄이라 접속·서버 기록이 없다. 게임 씬으로는 넘어가지 않는다.
    public sealed class TrailerContract : MonoBehaviour
    {
        [Serializable]
        private struct Signer
        {
            public string Nickname;

            // 컷 시작부터 이 도장이 찍히는 시각(초).
            public float StampAt;
        }

        private const string BootstrapSceneName = "Bootstrap";

        // 우상단 FPS·핑 표시.
        private const string DiagnosticsName = "RuntimeDiagnostics";

        // 가짜 팀원 ClientId. 실제 접속 번호와 겹치지 않게 크게 잡는다.
        private const ulong FakeClientIdBase = 9000;

        // 호스트 시작과 같은 프레임에 씬을 바꾸면 Netcode 씬 이벤트가 멈춘다(TrailerLauncher와 같다).
        private const float SettleSeconds = 0.5f;

        // 0번이 나(호스트), 나머지는 팀원 자리 순서.
        [SerializeField]
        private Signer[] _signers =
        {
            new Signer { Nickname = "NightShift", StampAt = 1.2f },
            new Signer { Nickname = "MoonWalker", StampAt = 1.9f },
            new Signer { Nickname = "LastCall", StampAt = 2.5f },
            new Signer { Nickname = "NoSignal", StampAt = 3.0f },
        };

        // 컷 시작부터 작업 시작(출발 연출)까지 초. 0이면 도장만 찍고 멈춘다.
        [SerializeField]
        private float _departAt = 4.2f;

        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            SceneManager.LoadScene(BootstrapSceneName);

            yield return new WaitUntil(() =>
                NetworkManager.Singleton != null
                && SceneManager.GetActiveScene().name == NetworkSession.MenuSceneName
            );
            StartCoroutine(TrailerLauncher.HideOpeningScreens());
            yield return new WaitForSecondsRealtime(SettleSeconds);

            if (_signers.Length > 0)
            {
                // 이번 실행에만 쓰는 게스트 이름이라 저장값은 바뀌지 않는다.
                PlayerAccount.TrySetGuestNickname(_signers[0].Nickname);
            }

            NetworkManager network = NetworkManager.Singleton;
            TrailerLauncher.UseFreeLocalPort(network);
            if (!network.IsListening && !network.StartHost())
            {
                Debug.LogError("[Trailer] 로컬 호스트를 시작하지 못했습니다.");
                yield break;
            }

            yield return null;
            network.SceneManager.LoadScene(NetworkSession.LobbySceneName, LoadSceneMode.Single);

            LobbyRoster roster = null;
            yield return new WaitUntil(() =>
            {
                roster = FindFirstObjectByType<LobbyRoster>();
                return roster != null && roster.IsSpawned && roster.Members.Count > 0;
            });
            var diagnostics = GameObject.Find(DiagnosticsName);
            if (diagnostics != null)
            {
                diagnostics.SetActive(false);
            }

            for (int i = 1; i < _signers.Length; i++)
            {
                roster.Members.Add(
                    new LobbyMember
                    {
                        ClientId = FakeClientIdBase + (ulong)i,
                        Nickname = new FixedString64Bytes(_signers[i].Nickname),
                        Seat = i,
                    }
                );
            }

            Debug.Log("[Trailer] Lobby 계약서 컷을 시작합니다.");
            // 녹화기(Recorder)는 60fps가 안 나오면 게임 시간을 늦춰 찍으므로 실제 시간(unscaledTime)이 아닌 게임 시간으로 잰다.
            float start = Time.time;
            for (int i = 0; i < _signers.Length; i++)
            {
                float at = _signers[i].StampAt;
                yield return new WaitUntil(() => Time.time - start >= at);
                Sign(roster, i == 0 ? network.LocalClientId : FakeClientIdBase + (ulong)i);
            }

            if (_departAt <= 0f)
            {
                yield break;
            }

            yield return new WaitUntil(() => Time.time - start >= _departAt);
            var dossier = FindFirstObjectByType<LobbyDossier>();
            if (dossier == null)
            {
                Debug.LogWarning("[Trailer] 계약서 서류철(LobbyDossier)을 찾지 못했습니다.");
                yield break;
            }

            // 출발 연출만 보여 주고 게임 씬은 열지 않는다.
            // 서류철은 내려간 뒤 3초 후 제자리로 돌아오므로(서버 거절 대비) 내려간 채로 멈춘다.
            dossier.Depart(() => dossier.StopAllCoroutines());
        }

        private static void Sign(LobbyRoster roster, ulong clientId)
        {
            for (int i = 0; i < roster.Members.Count; i++)
            {
                var member = roster.Members[i];
                if (member.ClientId != clientId)
                {
                    continue;
                }

                member.Signed = true;
                roster.Members[i] = member;
                return;
            }
        }
    }
}
