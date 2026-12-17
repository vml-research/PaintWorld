using JobExperienceWorld.UI;
using System;
using System.Collections;
using JobExperienceWorld.Character;
using JobExperienceWorld.Config;
using JobExperienceWorld.Server;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace JobExperienceWorld.Network
{
    public enum NetworkRole
    {
        Server,
        Host,
        Client,
    }

    /// <summary>
    /// config.json을 읽어 Unity Transport 주소를 설정하고, 실행 환경에 따라 Server/Host/Client로 시작한다.
    /// 역할 결정: 커맨드라인 -server / -client → Android는 Client → 에디터는 서버 창의 강제 역할 → _editorRole.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class NetworkBootstrap : MonoBehaviour
    {
        /// <summary>에디터 SessionState 키. 값 = (int)NetworkRole, 없으면 -1.</summary>
        public const string EditorForcedRoleKey = "JobExperience.ForcedNetworkRole";

        private const float ReconnectDelaySeconds = 3f;
        private const string ListenAddress = "0.0.0.0";

        [SerializeField] private NetworkRole _editorRole = NetworkRole.Host;
        [Tooltip("에디터에서만 사용 (NGO 접속 + 캐릭터 HTTP). 비워두면 config.json의 serverIp를 사용한다. 예: 127.0.0.1")]
        [SerializeField] private string _editorServerIpOverride = "";
        [Tooltip("서버 전용 실행 시 비활성화할 오브젝트 (OVRCameraRig 등)")]
        [SerializeField] private GameObject[] _clientOnlyObjects = Array.Empty<GameObject>();
        [SerializeField] private bool _showDebugGui = true;

        private NetworkManager _networkManager;
        private NetworkRole _role;
        private string _serverIp;
        private ushort _port;
        private bool _isQuitting;
        private Coroutine _reconnectRoutine;
        private bool _kicked;
        private bool _hasConsole;
        private float _connectionDeadline = float.PositiveInfinity;
        private bool _delayed, _recoveryPending, _connected;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // 관제 앱이 두 번 켜지면 두 번째 창은 UDP 7777을 못 잡고 "꺼짐"만 보였다 (2026-12-17). PC당 게임 서버 하나.
        private static System.Threading.Mutex _serverMutex;
        private static bool _duplicateServer;

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureSingleServer()
        {
            if (!IsServerLaunch()) return;
            try
            {
                _serverMutex = new System.Threading.Mutex(true, "PaintWorld.GameServer", out var created);
                if (created) return;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Network] 서버 중복 확인 실패, 그대로 시작: {e.Message}");
                return;
            }

            _duplicateServer = true;
            Debug.LogError("[Network] 게임 서버가 이미 실행 중이라 이 창은 닫는다.");
            if (!Application.isBatchMode)
            {
                MessageBoxW(IntPtr.Zero, "게임 서버(관제 앱)가 이미 켜져 있어요.\n작업 표시줄에서 먼저 켠 창을 찾아 주세요.\n이 창은 닫힙니다.",
                    "PaintWorld 서버", 0x30); // MB_ICONWARNING
            }

            Application.Quit();
        }
#else
        private static bool _duplicateServer => false;
#endif

        private IEnumerator Start()
        {
            if (_duplicateServer) yield break;
            _networkManager = GetComponent<NetworkManager>();
            _role = ResolveRole();
            // 진단: Windows 빌드도 Quest와 같은 Mobile 품질(렌더러)을 써야 화면이 같다.
            Debug.Log($"[Network] 역할 {_role}, 품질 {QualitySettings.names[QualitySettings.GetQualityLevel()]}");

            AppConfig config = null;
            yield return AppConfigLoader.Load(c => config = c);

#if UNITY_EDITOR
            if (!string.IsNullOrWhiteSpace(_editorServerIpOverride))
            {
                // 캐릭터 HTTP 서버(CharacterService)도 같은 주소를 쓰도록 공유 설정에 반영한다.
                config.serverIp = _editorServerIpOverride.Trim();
            }
#endif
            _serverIp = config.serverIp;
            _port = (ushort)config.gamePort;

            var transport = GetComponent<UnityTransport>();
            transport.SetConnectionData(_serverIp, _port, ListenAddress);

            _networkManager.OnClientConnectedCallback += HandleClientConnected;
            _networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            _networkManager.OnClientStopped += HandleClientStopped;
            _networkManager.OnClientStarted += HandleClientStarted;

#if UNITY_EDITOR || UNITY_STANDALONE
            // PC 한 대에서 에디터와 Windows 클라이언트를 번갈아 클릭해도, 포커스 잃은 쪽이 멈춰 접속이 끊기지 않게 한다.
            Application.runInBackground = true;
#endif

            if (_role == NetworkRole.Server)
            {
                foreach (var go in _clientOnlyObjects)
                {
                    if (go != null)
                    {
                        go.SetActive(false);
                    }
                }

                Application.targetFrameRate = 60; // 서버가 CPU를 100% 쓰지 않게
                if (!Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    // 화면 있는 서버(서버_관제.bat, 에디터 Server Play) = 관제 앱: 관찰 카메라 + 운영 패널 (지시서 017)
                    ServerConsole.Create(config.httpPort);
                    _hasConsole = true;
                }
            }

            if (_role != NetworkRole.Client)
            {
                // 경기장에서 번 장식 포인트를 캐릭터 서버로 보낸다 (지시서 026, 헤드리스·창 서버·Host 모두)
                PointsReporter.Create(config.httpPort);
            }

            if (_role == NetworkRole.Client) _connectionDeadline = Time.unscaledTime + 10f;
            StartNetwork();
            if (_hasConsole) StartCoroutine(RefreshConsoleCharacters());
        }

        private IEnumerator RefreshConsoleCharacters()
        {
            var interval = new WaitForSecondsRealtime(5f);
            while (!_isQuitting)
            {
                if (_networkManager.IsServer && _networkManager.ConnectedClientsIds.Count > 0)
                {
                    yield return CharacterService.Instance.LoadList(_ => { });
                }

                yield return interval;
            }
        }

        private void Update()
        {
            if (_role != NetworkRole.Client || _kicked || _isQuitting) return;
            if (!_connected && Time.unscaledTime >= _connectionDeadline)
            {
                _delayed = true;
                AnnouncementDisplay.TryShowConnection("게임 서버 연결이 늦어지고 있어요. 다시 연결 중이에요.", 0f);
            }
            else if (_recoveryPending && AnnouncementDisplay.TryShowConnection("게임 서버에 연결됐어요.", 3f))
            {
                _recoveryPending = false;
            }
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnDestroy()
        {
            if (_networkManager == null)
            {
                return;
            }

            _networkManager.OnClientConnectedCallback -= HandleClientConnected;
            _networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            _networkManager.OnClientStopped -= HandleClientStopped;
            _networkManager.OnClientStarted -= HandleClientStarted;
        }

        /// <summary>
        /// 화면 없는 게임 서버로 실행됐는지 (커맨드라인 -server, batchmode, 에디터 서버 창의 Server 강제 역할).
        /// 타이틀 씬은 이때 메뉴 없이 바로 World를 불러온다.
        /// </summary>
        public static bool IsServerLaunch()
        {
            if (Application.isBatchMode || RoleFromCommandLine() == NetworkRole.Server)
            {
                return true;
            }

#if UNITY_EDITOR
            return UnityEditor.SessionState.GetInt(EditorForcedRoleKey, -1) == (int)NetworkRole.Server;
#else
            return false;
#endif
        }

        private static NetworkRole? RoleFromCommandLine()
        {
            foreach (var arg in Environment.GetCommandLineArgs())
            {
                if (string.Equals(arg, "-server", StringComparison.OrdinalIgnoreCase))
                {
                    return NetworkRole.Server;
                }

                if (string.Equals(arg, "-client", StringComparison.OrdinalIgnoreCase))
                {
                    return NetworkRole.Client;
                }
            }

            return null;
        }

        private NetworkRole ResolveRole()
        {
            var fromArgs = RoleFromCommandLine();
            if (fromArgs.HasValue)
            {
                return fromArgs.Value;
            }

#if UNITY_EDITOR
            // 에디터 서버 창(Tools/Server/Server Control)의 "게임 서버로 Play"가 씬을 바꾸지 않고 역할을 지정한다.
            var forced = UnityEditor.SessionState.GetInt(EditorForcedRoleKey, -1);
            if (forced >= 0)
            {
                return (NetworkRole)forced;
            }

            return _editorRole;
#else
            return NetworkRole.Client;
#endif
        }

        private void StartNetwork()
        {
            bool started;
            switch (_role)
            {
                case NetworkRole.Server:
                    started = _networkManager.StartServer();
                    Debug.Log($"[Network] Server 시작 (port {_port}): {started}");
                    break;
                case NetworkRole.Host:
                    started = _networkManager.StartHost();
                    Debug.Log($"[Network] Host 시작 (port {_port}): {started}");
                    break;
                default:
                    started = _networkManager.StartClient();
                    Debug.Log($"[Network] Client → {_serverIp}:{_port} 접속 시도: {started}");
                    break;
            }

            if (!started && _role == NetworkRole.Client)
            {
                ScheduleReconnect();
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (_networkManager.IsServer)
            {
                Debug.Log($"[Network] 클라이언트 접속: {clientId} (현재 {_networkManager.ConnectedClientsIds.Count}명)");
            }
            else if (clientId == _networkManager.LocalClientId)
            {
                _connected = true;
                _recoveryPending = _delayed;
                _delayed = false;
                Debug.Log($"[Network] 서버 접속 완료 (clientId {clientId})");
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (_networkManager.IsServer)
            {
                Debug.Log($"[Network] 클라이언트 퇴장: {clientId}");
            }
            else
            {
                var reason = _networkManager.DisconnectReason;
                Debug.LogWarning($"[Network] 서버 연결 끊김{(string.IsNullOrEmpty(reason) ? "" : $": {reason}")}");
            }
        }

        // 운영자 공지·광장으로 보내기 (서버 관제 앱). 핸들러는 접속을 시작할 때마다 새 CustomMessagingManager에 등록한다.
        private void HandleClientStarted()
        {
            if (!_networkManager.IsServer)
            {
                ServerMessages.RegisterClientHandlers(_networkManager);
            }
        }

        private void HandleClientStopped(bool wasHost)
        {
            if (_role != NetworkRole.Client)
            {
                return;
            }

            ServerMessages.UnregisterClientHandlers(_networkManager);
            // 첫 연결 실패가 반복돼도 최초 10초 기준을 다시 시작하지 않는다.
            if (_connected) _connectionDeadline = Time.unscaledTime;
            _connected = false;
            _recoveryPending = false;
            if (_networkManager.DisconnectReason == ServerMessages.KickReason)
            {
                // 운영자가 내보냈으면 자동 재접속하지 않는다 (앱을 다시 켜면 들어올 수 있음).
                _kicked = true;
                AnnouncementDisplay.ShowPersistent(ServerMessages.KickReason + ". 앱을 다시 켜면 들어올 수 있어요.");
                return;
            }

            ScheduleReconnect();
        }

        private void ScheduleReconnect()
        {
            if (_isQuitting || _kicked || _reconnectRoutine != null)
            {
                return;
            }

            _reconnectRoutine = StartCoroutine(ReconnectAfterDelay());
        }

        private IEnumerator ReconnectAfterDelay()
        {
            Debug.Log($"[Network] {ReconnectDelaySeconds}초 후 재접속 시도");
            yield return new WaitForSeconds(ReconnectDelaySeconds);
            _reconnectRoutine = null;

            if (!_isQuitting && !_kicked && !_networkManager.IsListening)
            {
                StartNetwork();
            }
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        private void OnGUI()
        {
            if (!_showDebugGui || _networkManager == null || _hasConsole) // 관제 패널이 같은 정보를 보인다
            {
                return;
            }

            string status;
            if (_networkManager.IsServer)
            {
                status = $"{_role} | 접속 {_networkManager.ConnectedClientsIds.Count}명 | port {_port}";
            }
            else if (_networkManager.IsConnectedClient)
            {
                status = $"Client | 연결됨 {_serverIp}:{_port} | id {_networkManager.LocalClientId}";
            }
            else
            {
                status = _kicked ? "Client | 운영자가 연결을 끊음" : $"Client | 연결 중... {_serverIp}:{_port}";
            }

            UiOverlay.Panel(new Rect(4, 5, 420, 34));
            UiOverlay.Label(new Rect(12, 10, 400, 24), status, 16);
        }
#endif
    }
}
