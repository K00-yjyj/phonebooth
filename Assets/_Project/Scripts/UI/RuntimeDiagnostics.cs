using System.Collections.Generic;
using TMPro;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Analytics;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;

namespace FactoryEscape.UI
{
    public sealed class RuntimeDiagnostics : MonoBehaviour
    {
        private const float SampleSeconds = 0.5f;
        private const float LossWindowSeconds = 5f;
        public static float HudTopInset { get; private set; }

        private struct LossSample
        {
            public float Time;
            public long Packets;
            public long Lost;
        }

        private readonly Queue<LossSample> _lossSamples = new(12);
        private Canvas _canvas;
        private TMP_Text _summary;
        private TMP_Text _details;
        private TMP_FontAsset _summaryFont;
        private TMP_FontAsset _detailsFont;
        private Material _summaryMaterial;
        private Material _detailsMaterial;
        private float _elapsed;
        private int _frames;
        private string _fps = "--";
        private float _frameTime;
        private UnityTransport _transport;
        private DriverStatistics _previousTraffic;
        private bool _hasTrafficSample;
        private ulong _peerSignature;
        private long _previousPackets;
        private long _previousLost;
        private long _windowPackets;
        private long _windowLost;
        private bool _hasLossSample;
        private int _displayRows;
        private string _activeSceneName;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateRuntime()
        {
            var root = new GameObject("RuntimeDiagnostics", typeof(RectTransform), typeof(Canvas));
            DontDestroyOnLoad(root);
            root.AddComponent<RuntimeDiagnostics>();
        }

        private void Awake()
        {
            _canvas = GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // 로딩 화면(32001) 위에도 표시를 유지한다.
            _canvas.sortingOrder = 32002;
            var scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _summary = CreateLabel("Summary", 16f, -20f);
            _details = CreateLabel("Details", 13f, -42f);
            Canvas.preWillRenderCanvases += RefreshFontMaterials;
            GameSettings.Changed += RefreshSettings;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            _activeSceneName = SceneManager.GetActiveScene().name;
            RefreshSettings();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= RefreshSettings;
            Canvas.preWillRenderCanvases -= RefreshFontMaterials;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            if (_summaryMaterial != null)
            {
                Destroy(_summaryMaterial);
            }
            if (_detailsMaterial != null)
            {
                Destroy(_detailsMaterial);
            }
            HudTopInset = 0f;
        }

        private TMP_Text CreateLabel(string name, float fontSize, float y)
        {
            var label = new GameObject(
                name,
                typeof(RectTransform),
                typeof(TextMeshProUGUI)
            ).GetComponent<TMP_Text>();
            label.transform.SetParent(transform, false);
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.sizeDelta = new Vector2(1350f, 26f);
            rect.anchoredPosition = new Vector2(-24f, y);
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.TopRight;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.color = new Color32(231, 233, 230, 255);
            label.gameObject.AddComponent<LocalizedFontBinding>().SetFontEntry("Telephone");
            return label;
        }

        private void RefreshSettings()
        {
            _elapsed = 0f;
            _frames = 0;
            _fps = "--";
            _frameTime = 0f;
            _hasTrafficSample = false;
            ResetLoss();
            RefreshDisplay(0f);
            RefreshVisibility();
        }

        private void Update()
        {
            RefreshVisibility();
            if (!_canvas.enabled)
            {
                return;
            }
            _elapsed += Time.unscaledDeltaTime;
            _frames++;
            if (_elapsed < SampleSeconds)
            {
                return;
            }
            _fps = (_frames / _elapsed).ToString("0");
            _frameTime = _elapsed * 1000f / _frames;
            RefreshDisplay(_elapsed);
            _elapsed = 0f;
            _frames = 0;
        }

        private void OnActiveSceneChanged(Scene previous, Scene current)
        {
            _activeSceneName = current.name;
            RefreshVisibility();
        }

        private void RefreshVisibility()
        {
            bool intro =
                string.IsNullOrEmpty(_activeSceneName)
                || _activeSceneName == "Bootstrap"
                || (
                    _activeSceneName == "opening"
                    && (!FrontendWarning.Acknowledged || !FrontendBrandIntro.IsComplete)
                );
            _canvas.enabled =
                !intro && GameSettings.Current.VisibleDiagnostics != DiagnosticMetric.None;
            HudTopInset = _canvas.enabled ? Mathf.Max(0f, _displayRows * 20f - 2f) : 0f;
        }

        private void RefreshDisplay(float elapsed)
        {
            string ping = "--";
            string loss = "--";
            string connection = Translate("diagnosticsOffline");
            var manager = NetworkManager.Singleton;
            bool connected = manager != null && manager.IsListening && !manager.ShutdownInProgress;
            if (connected && !manager.IsServer && !manager.IsConnectedClient)
            {
                connected = false;
                connection = Translate("diagnosticsConnecting");
            }
            if (!connected)
            {
                _transport = null;
                _hasTrafficSample = false;
                ResetLoss();
                SetDisplay(ping, loss, connection, "--", "--", "--", "--");
                return;
            }

            var transport = manager.NetworkConfig.NetworkTransport;
            var unityTransport = transport as UnityTransport;
            bool hasDriver = unityTransport != null && unityTransport.GetNetworkDriver().IsCreated;
            if (_transport != unityTransport)
            {
                _hasTrafficSample = false;
                ResetLoss();
            }
            int peers = 0;
            ulong maxRtt = 0;
            long packets = 0;
            long lost = 0;
            float jitter = 0f;
            ulong signature = 0;
            bool canMeasureLoss = hasDriver;
            if (manager.IsServer)
            {
                foreach (ulong clientId in manager.ConnectedClientsIds)
                {
                    if (clientId == manager.LocalClientId)
                    {
                        continue;
                    }
                    peers++;
                    maxRtt = System.Math.Max(maxRtt, transport.GetCurrentRtt(clientId));
                    canMeasureLoss &=
                        hasDriver
                        && ReadLossCounters(
                            manager,
                            unityTransport,
                            clientId,
                            ref packets,
                            ref lost,
                            ref signature,
                            ref jitter
                        );
                }
                connection = string.Format(Translate("diagnosticsHostPeers"), peers);
            }
            else
            {
                peers = 1;
                maxRtt = transport.GetCurrentRtt(NetworkManager.ServerClientId);
                canMeasureLoss &=
                    hasDriver
                    && ReadLossCounters(
                        manager,
                        unityTransport,
                        NetworkManager.ServerClientId,
                        ref packets,
                        ref lost,
                        ref signature,
                        ref jitter
                    );
                connection = Translate("diagnosticsClient");
            }
            if (peers > 0)
            {
                ping = maxRtt + " ms";
            }
            if (peers > 0 && canMeasureLoss)
            {
                loss = SampleLoss(packets, lost, signature);
            }
            else
            {
                ResetLoss();
            }

            string bandwidth = "--";
            string packetRate = "--";
            string packetTotal = "--";
            if (hasDriver)
            {
                var traffic = unityTransport.GetNetworkDriver().GetStatistics();
                bool reset =
                    traffic.RxTotalBytes < _previousTraffic.RxTotalBytes
                    || traffic.TxTotalBytes < _previousTraffic.TxTotalBytes
                    || traffic.RxTotalPackets < _previousTraffic.RxTotalPackets
                    || traffic.TxTotalPackets < _previousTraffic.TxTotalPackets;
                if (_hasTrafficSample && !reset && elapsed > 0f)
                {
                    float rx = (traffic.RxTotalBytes - _previousTraffic.RxTotalBytes) / elapsed;
                    float tx = (traffic.TxTotalBytes - _previousTraffic.TxTotalBytes) / elapsed;
                    float rxPackets =
                        (traffic.RxTotalPackets - _previousTraffic.RxTotalPackets) / elapsed;
                    float txPackets =
                        (traffic.TxTotalPackets - _previousTraffic.TxTotalPackets) / elapsed;
                    bandwidth = $"{rx / 1024f:0.0}/{tx / 1024f:0.0} KiB/s";
                    packetRate = $"{rxPackets:0}/{txPackets:0} pkt/s";
                }
                packetTotal = $"{traffic.RxTotalPackets}/{traffic.TxTotalPackets}";
                _previousTraffic = traffic;
                _hasTrafficSample = true;
            }
            _transport = unityTransport;
            SetDisplay(
                ping,
                loss,
                connection,
                peers > 0 && canMeasureLoss && packets > 0 ? $"{jitter:0.0} ms" : "--",
                bandwidth,
                packetRate,
                packetTotal
            );
        }

        private void SetDisplay(
            string ping,
            string loss,
            string connection,
            string jitter,
            string bandwidth,
            string packetRate,
            string packetTotal
        )
        {
            var metrics = GameSettings.Current.VisibleDiagnostics;
            var basic = new List<string>(3);
            var performance = new List<string>(3);
            var traffic = new List<string>(3);
            if ((metrics & DiagnosticMetric.Fps) != 0)
            {
                basic.Add($"<size=13><color=#B4BAB5>FPS</color></size>  {_fps}");
            }
            if ((metrics & DiagnosticMetric.Ping) != 0)
            {
                basic.Add(
                    $"<size=13><color=#B4BAB5>{Translate("diagnosticsPing")}</color></size>  {ping}"
                );
            }
            if ((metrics & DiagnosticMetric.Loss) != 0)
            {
                basic.Add(
                    $"<size=13><color=#B4BAB5>{Translate("diagnosticsLossShort")}</color></size>  {loss}"
                );
            }
            if ((metrics & DiagnosticMetric.FrameTime) != 0)
            {
                performance.Add($"{Translate("diagnosticsFrameShort")} {_frameTime:0.0} ms");
            }
            if ((metrics & DiagnosticMetric.Connection) != 0)
            {
                performance.Add(connection);
            }
            if ((metrics & DiagnosticMetric.Jitter) != 0)
            {
                performance.Add($"{Translate("diagnosticsJitterShort")} {jitter}");
            }
            if ((metrics & DiagnosticMetric.Bandwidth) != 0)
            {
                traffic.Add(bandwidth);
            }
            if ((metrics & DiagnosticMetric.PacketRate) != 0)
            {
                traffic.Add(packetRate);
            }
            if ((metrics & DiagnosticMetric.PacketTotal) != 0)
            {
                traffic.Add($"{Translate("diagnosticsTotalShort")} {packetTotal}");
            }
            const string Separator = "<space=8><color=#929A93>·</color><space=8>";
            _summary.text = string.Join(Separator, basic);
            _summary.gameObject.SetActive(basic.Count > 0);
            _details.text = "<line-height=20>" + string.Join("  ·  ", performance);
            if (traffic.Count > 0)
            {
                if (performance.Count > 0)
                {
                    _details.text += "\n";
                }
                _details.text +=
                    Translate("diagnosticsRxTx") + "  " + string.Join("  ·  ", traffic);
            }
            _details.text += "</line-height>";
            _details.gameObject.SetActive(performance.Count > 0 || traffic.Count > 0);
            _displayRows =
                (basic.Count > 0 ? 1 : 0)
                + (performance.Count > 0 ? 1 : 0)
                + (traffic.Count > 0 ? 1 : 0);
            _details.rectTransform.sizeDelta = new Vector2(1450f, 44f);
            _details.rectTransform.anchoredPosition = new Vector2(
                -24f,
                basic.Count > 0 ? -42f : -20f
            );
        }

        private void RefreshFontMaterials()
        {
            ApplyOutline(_summary, ref _summaryFont, ref _summaryMaterial);
            ApplyOutline(_details, ref _detailsFont, ref _detailsMaterial);
        }

        private static void ApplyOutline(
            TMP_Text label,
            ref TMP_FontAsset font,
            ref Material material
        )
        {
            if (label.font == null)
            {
                return;
            }
            if (font != label.font || material == null)
            {
                if (material != null)
                {
                    Destroy(material);
                }
                // 언어별 폰트 로드 후 표시 전용 재질에 외곽선을 적용한다.
                font = label.font;
                material = new Material(font.material);
                material.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.2f);
                material.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(12, 14, 12, 255));
                material.EnableKeyword("OUTLINE_ON");
            }
            if (label.fontSharedMaterial != material)
            {
                label.fontSharedMaterial = material;
            }
        }

        private static bool ReadLossCounters(
            NetworkManager manager,
            UnityTransport transport,
            ulong clientId,
            ref long packets,
            ref long lost,
            ref ulong signature,
            ref float jitter
        )
        {
            ulong transportId = manager.GetTransportIdFromClientId(clientId);
            if (
                transportId == ulong.MaxValue
                || UnsafeUtility.SizeOf<NetworkConnection>() != sizeof(ulong)
            )
            {
                return false;
            }
            // UnityTransport 2.13은 NetworkConnection 8바이트를 Transport ID로 사용한다.
            var connection = UnsafeUtility.As<ulong, NetworkConnection>(ref transportId);
            ref var driver = ref transport.GetNetworkDriver();
            if (driver.GetConnectionState(connection) != NetworkConnection.State.Connected)
            {
                return false;
            }
            var statistics = driver.GetConnectionStatistics(connection);
            var stats = statistics.Reliable;
            jitter = Mathf.Max(jitter, statistics.Latency.StandardDeviation);
            // 재전송도 전송 시도에 포함해 재시도 횟수가 손실률을 부풀리지 않게 한다.
            packets +=
                (long)stats.PacketsReceived
                + stats.PacketsSent
                + stats.PacketsDropped
                + stats.PacketsResent;
            lost += (long)stats.PacketsDropped + stats.PacketsResent;
            signature = unchecked(signature * 397 ^ transportId ^ clientId);
            return true;
        }

        private string SampleLoss(long packets, long lost, ulong signature)
        {
            if (!_hasLossSample || signature != _peerSignature || packets < _previousPackets)
            {
                ResetLoss();
            }
            if (_hasLossSample)
            {
                var sample = new LossSample
                {
                    Time = Time.unscaledTime,
                    Packets = System.Math.Max(0, packets - _previousPackets),
                    Lost = System.Math.Max(0, lost - _previousLost),
                };
                _lossSamples.Enqueue(sample);
                _windowPackets += sample.Packets;
                _windowLost += sample.Lost;
            }
            while (
                _lossSamples.Count > 0
                && Time.unscaledTime - _lossSamples.Peek().Time > LossWindowSeconds
            )
            {
                var expired = _lossSamples.Dequeue();
                _windowPackets -= expired.Packets;
                _windowLost -= expired.Lost;
            }
            _previousPackets = packets;
            _previousLost = lost;
            _peerSignature = signature;
            _hasLossSample = true;
            return _windowPackets > 0
                ? Mathf.Clamp(100f * _windowLost / _windowPackets, 0f, 100f).ToString("0.0") + "%"
                : "--";
        }

        private void ResetLoss()
        {
            _lossSamples.Clear();
            _windowPackets = 0;
            _windowLost = 0;
            _hasLossSample = false;
        }

        private static string Translate(string key)
        {
            var initialization = LocalizationSettings.InitializationOperation;
            return initialization.IsDone
                ? LocalizationSettings.StringDatabase.GetLocalizedString("Frontend", key)
                : "--";
        }
    }
}
