using System;
using System.Collections.Generic;
using JobExperienceWorld.Network;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Player;
using JobExperienceWorld.Race;
using JobExperienceWorld.Server;
using JobExperienceWorld.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 한 판 (지시서 054a, 미로 방의 씬 NetworkObject, 서버 권한).
    /// 미로 방이 비면 새 시드(지도) → 누가 미로 칸에 들어서면 판 시작: 필요한 병 수를 정하고 병을 놓는다 →
    /// 병 위를 지나가면 줍고(한 사람 하나), 출구 칸에 들고 가면 출구 문에 붓는다 → 다 차면 문이 열리고 출구 방에 들어간 사람마다 탈출.
    /// 잡히면 든 병을 그 자리에 떨어뜨린다 (MazeDirector → ServerDrop). 손도장: 트리거(데스크톱 F)로 손전등이 가리키는 곳에 내 색 손도장.
    /// </summary>
    public class MazeRun : NetworkBehaviour
    {
        public enum JarState : byte { Hidden, Floor, Carried, Poured }

        public struct Jar : INetworkSerializable, IEquatable<Jar>
        {
            public Vector3 Position;
            public ulong Carrier;
            public byte State;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref Position);
                serializer.SerializeValue(ref Carrier);
                serializer.SerializeValue(ref State);
            }

            public bool Equals(Jar other) => Position == other.Position && Carrier == other.Carrier && State == other.State;
        }

        private const float TickSeconds = 0.1f;
        private const int StampPool = 60;
        private const float StampCooldown = 0.6f, StampSize = 0.55f;
        private static readonly Color DoorIdle = new Color(0.32f, 0.32f, 0.34f);

        public static MazeRun Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [SerializeField] private MazeMap _map;
        [Tooltip("출구 칸 북쪽 문 (충돌체 + 판). 다 부으면 꺼진다")]
        [SerializeField] private GameObject _door;
        [SerializeField] private UnityEngine.UI.Text _doorSign;
        [Tooltip("출구 문의 색 띠 8개 (필요한 수만큼 보이고, 부은 만큼 색이 찬다)")]
        [SerializeField] private Renderer[] _doorStripes = Array.Empty<Renderer>();
        [SerializeField] private Material _glow, _glowAdditive;
        [SerializeField] private Mesh _jarMesh;

        private readonly NetworkVariable<int> _seed = new NetworkVariable<int>(0);
        private readonly NetworkVariable<byte> _needed = new NetworkVariable<byte>(0);
        private readonly NetworkVariable<byte> _poured = new NetworkVariable<byte>(0);
        private readonly NetworkVariable<double> _startTime = new NetworkVariable<double>(-1);
        private readonly NetworkVariable<double> _openTime = new NetworkVariable<double>(-1);
        private NetworkList<Jar> _jars;

        // 서버
        private float _nextTick, _emptySince = -1f;
        private readonly HashSet<ulong> _escaped = new HashSet<ulong>();
        private readonly Dictionary<ulong, int> _stampSlot = new Dictionary<ulong, int>();
        private readonly List<NetworkPlayer> _inRoom = new List<NetworkPlayer>();
        private int _salt;

        // 화면
        private Transform[] _jarViews = Array.Empty<Transform>();
        private Renderer[] _jarRenderers = Array.Empty<Renderer>();
        private MaterialPropertyBlock _block;
        private Texture2D _handTexture;
        private Material _stampMaterial;
        private Transform[] _stamps = Array.Empty<Transform>();
        private float[] _stampBorn = Array.Empty<float>();
        private Color[] _stampColor = Array.Empty<Color>();
        private float _nextStamp;
        private bool _triggerWasDown;
        private bool _goalDirty;
        private float _localResult = -1f;

        /// <summary>판이 시작됐다 (미로 칸에 누가 들어섬)</summary>
        public bool Running => IsSpawned && _startTime.Value >= 0;
        public bool DoorOpen => IsSpawned && _openTime.Value >= 0;
        public int Needed => _needed.Value;
        public int Poured => _poured.Value;
        public int Seed => _seed.Value;
        /// <summary>판 시작 서버 시각 (없으면 −1)</summary>
        public double StartTime => _startTime.Value;

        private void Awake()
        {
            _jars = new NetworkList<Jar>();
            _block = new MaterialPropertyBlock();
            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_handTexture != null) Destroy(_handTexture);
            if (_stampMaterial != null) Destroy(_stampMaterial);
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            _seed.OnValueChanged += OnSeedChanged;
            _jars.OnListChanged += GoalChanged;
            _needed.OnValueChanged += GoalChanged;
            _poured.OnValueChanged += GoalChanged;
            _startTime.OnValueChanged += GoalChanged;
            _openTime.OnValueChanged += GoalChanged;
            _goalDirty = true;
            if (IsServer)
            {
                _salt = Environment.TickCount;
                ServerNewMap();
            }
            else if (_seed.Value != 0 && _map != null)
            {
                _map.Build(_seed.Value);
            }

            if (NetworkVisuals.Renders(this)) BuildViews();
        }

        public override void OnNetworkDespawn()
        {
            _seed.OnValueChanged -= OnSeedChanged;
            _jars.OnListChanged -= GoalChanged;
            _needed.OnValueChanged -= GoalChanged;
            _poured.OnValueChanged -= GoalChanged;
            _startTime.OnValueChanged -= GoalChanged;
            _openTime.OnValueChanged -= GoalChanged;
            _localResult = -1f;
            ZoneGoal.Clear();
        }

        private void GoalChanged<T>(T previous, T current) => _goalDirty = true;
        private void GoalChanged(NetworkListEvent<Jar> change) => _goalDirty = true;

        private void LateUpdate()
        {
            if (!IsSpawned || !IsClient) return;
            var local = PlayerLocomotion.Local;
            if (local == null || WorldZones.Instance == null || !InMyZone())
            {
                _localResult = -1f;
                ZoneGoal.Clear();
                return;
            }

            // 출구 방에 남은 사람의 기록은 다음 지도와 별개다.
            if (_localResult >= 0f && !MazeGrid.InExitRoom(local.transform.position))
            {
                _localResult = -1f;
                _goalDirty = true;
            }
            if (!_goalDirty && ZoneGoal.Text.Length != 0) return;
            _goalDirty = false;
            ZoneGoal.Set(_localResult >= 0f ? $"탈출 성공! 팀 {RaceRecords.Format(_localResult)}"
                : DoorOpen ? "출구 문이 열렸어요! 출구 방으로"
                : !Running ? "목표: 미로에서 물감 병을 찾아요"
                : Carrying(NetworkManager.LocalClientId) ? "병을 들었어요 · 북동쪽 출구 문으로"
                : $"물감 병 {Poured}/{Needed} · 찾아서 출구 문에 부어요");
        }

        private void OnSeedChanged(int previous, int current)
        {
            if (current != 0 && _map != null) _map.Build(current);
        }

        // ───────────────────────── 서버 ─────────────────────────

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer && Time.time >= _nextTick)
            {
                _nextTick = Time.time + TickSeconds;
                ServerTick();
            }

            if (NetworkVisuals.Renders(this))
            {
                UpdateJarViews();
                UpdateDoor();
                UpdateStamps();
                if (IsClient) UpdateStampInput();
            }
        }

        /// <summary>서버: 새 지도 (관제 앱 [새 지도]도 이것). 판을 비운다.</summary>
        public void ServerNewMap()
        {
            if (!IsServer) return;
            _salt++;
            _seed.Value = MazeRunRules.NextSeed(_seed.Value, _salt);
            _needed.Value = 0;
            _poured.Value = 0;
            _startTime.Value = -1;
            _openTime.Value = -1;
            _jars.Clear();
            _escaped.Clear();
            _emptySince = -1f;
            Debug.Log($"[MazeRun] 새 지도 시드 {_seed.Value}");
        }

        private void ServerTick()
        {
            var now = NetworkManager.ServerTime.Time;
            _inRoom.Clear();
            var inMaze = 0;
            var inHallOrMaze = 0;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                if (client.PlayerObject == null || !client.PlayerObject.TryGetComponent<NetworkPlayer>(out var player) || player.Feet == null) continue;
                var feet = player.Feet.position;
                var cell = MazeGrid.TryCell(feet, out _);
                var hall = MazeGrid.InEntranceHall(feet);
                if (cell || hall || MazeGrid.InExitRoom(feet)) _inRoom.Add(player);
                if (cell) inMaze++;
                if (cell || hall) inHallOrMaze++;
            }

            // 미로·입구 홀이 비면 잠시 뒤 새 지도 (출구 방에 남은 사람은 상관없음)
            if (inHallOrMaze == 0)
            {
                if (_startTime.Value >= 0)
                {
                    if (_emptySince < 0f) _emptySince = Time.time;
                    else if (Time.time - _emptySince >= MazeRunRules.EmptyResetSeconds) ServerNewMap();
                }
            }
            else
            {
                _emptySince = -1f;
            }

            if (_startTime.Value < 0)
            {
                if (inMaze > 0) ServerStart(now, inHallOrMaze);
                return;
            }

            for (var i = 0; i < _jars.Count; i++)
            {
                var jar = _jars[i];
                if (jar.State == (byte)JarState.Carried)
                {
                    var carrier = FindPlayer(jar.Carrier);
                    if (carrier == null || !MazeGrid.TryCell(carrier.Feet.position, out var cell))
                    {
                        // 든 사람이 미로를 떠남 (광장으로·접속 끊김): 처음 자리로 되돌린다
                        if (carrier == null || !MazeGrid.InExitRoom(carrier.Feet.position))
                        {
                            jar.State = (byte)JarState.Floor;
                            jar.Carrier = 0;
                            jar.Position = SpotPosition(i);
                            _jars[i] = jar;
                        }

                        continue;
                    }

                    if (cell == MazeGrid.Exit && _openTime.Value < 0) ServerPour(i, carrier, now);
                }
            }

            foreach (var player in _inRoom)
            {
                var feet = player.Feet.position;
                if (MazeGrid.TryCell(feet, out _) && !Carrying(player.OwnerClientId)) TryPickup(player, feet);
                if (_openTime.Value >= 0 && MazeGrid.InExitRoom(feet) && _escaped.Add(player.OwnerClientId))
                {
                    ServerAward(player, MazeRunRules.CoinsEscape);
                    EscapedRpc((float)(_openTime.Value - _startTime.Value), RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp));
                }
            }
        }

        private void ServerStart(double now, int participants)
        {
            var grid = MazeGrid.Current;
            var needed = MazeRunRules.NeededJars(participants);
            var placed = MazeRunRules.PlacedJars(needed, grid.JarSpots.Count);
            _jars.Clear();
            for (var i = 0; i < placed; i++)
            {
                _jars.Add(new Jar { Position = SpotPosition(i), State = (byte)JarState.Floor });
            }

            _needed.Value = (byte)needed;
            _poured.Value = 0;
            _startTime.Value = now;
            _openTime.Value = -1;
            _escaped.Clear();
            Debug.Log($"[MazeRun] 판 시작: {participants}명 · 병 {needed}개 필요 (놓은 병 {placed})");
            StartedRpc(needed);
        }

        // 병 자리 i: 칸 중심에서 시드로 정한 방향으로 0.9 m (책상·길 한가운데를 피함)
        private static Vector3 SpotPosition(int i)
        {
            var grid = MazeGrid.Current;
            var cell = grid.JarSpots[i % grid.JarSpots.Count];
            var angle = ((grid.Seed >> (i % 16)) & 7) * 45f + 22.5f;
            return MazeGrid.Center(cell) + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 0.9f;
        }

        private bool Carrying(ulong client)
        {
            foreach (var jar in _jars)
            {
                if (jar.State == (byte)JarState.Carried && jar.Carrier == client) return true;
            }

            return false;
        }

        private void TryPickup(NetworkPlayer player, Vector3 feet)
        {
            for (var i = 0; i < _jars.Count; i++)
            {
                var jar = _jars[i];
                if (jar.State != (byte)JarState.Floor) continue;
                var offset = jar.Position - feet;
                offset.y = 0f;
                if (offset.sqrMagnitude > MazeRunRules.PickupDistance * MazeRunRules.PickupDistance) continue;
                jar.State = (byte)JarState.Carried;
                jar.Carrier = player.OwnerClientId;
                _jars[i] = jar;
                PickedRpc(RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp));
                return;
            }
        }

        private void ServerPour(int index, NetworkPlayer player, double now)
        {
            var jar = _jars[index];
            jar.State = (byte)JarState.Poured;
            jar.Carrier = 0;
            _jars[index] = jar;
            _poured.Value++;
            ServerAward(player, MazeRunRules.CoinsPerPour);
            var open = _poured.Value >= _needed.Value;
            if (open) _openTime.Value = now;
            PouredRpc(_poured.Value, _needed.Value, open ? (float)(now - _startTime.Value) : -1f);
            Debug.Log($"[MazeRun] 병 붓기 {_poured.Value}/{_needed.Value}{(open ? " → 문 열림" : "")}");
        }

        /// <summary>서버: 잡힌 사람이 든 병을 발밑에 떨어뜨린다.</summary>
        public void ServerDrop(ulong client, Vector3 feet)
        {
            if (!IsServer) return;
            for (var i = 0; i < _jars.Count; i++)
            {
                var jar = _jars[i];
                if (jar.State != (byte)JarState.Carried || jar.Carrier != client) continue;
                jar.State = (byte)JarState.Floor;
                jar.Carrier = 0;
                jar.Position = new Vector3(feet.x, WorldLayout.MazeShift.y, feet.z);
                _jars[i] = jar;
            }
        }

        private NetworkPlayer FindPlayer(ulong clientId) =>
            NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) && client.PlayerObject != null &&
            client.PlayerObject.TryGetComponent<NetworkPlayer>(out var player) && player.Feet != null ? player : null;

        private static void ServerAward(NetworkPlayer player, int amount)
        {
            if (player == null || amount <= 0) return;
            var paint = player.GetComponent<PaintPlayerState>();
            if (paint != null) paint.ServerAddPoints(amount, "maze");
            else PointsReporter.Add(player.CharacterId, amount, "maze");
        }

        // ───────────────────────── 알림 ─────────────────────────

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void StartedRpc(int needed)
        {
            if (InMyZone()) AnnouncementDisplay.Show($"물감 병 {needed}개를 찾아 출구 문에 부어요!", 4f);
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void PickedRpc(RpcParams rpcParams)
        {
            AnnouncementDisplay.Show("병을 들었어요! 북동쪽 출구 문으로", 2.5f);
            PaintSfx.Instance?.Play2D(PaintSfx.Clip.InkPack, 0.6f);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void PouredRpc(int poured, int needed, float teamSeconds)
        {
            if (!InMyZone()) return;
            if (teamSeconds >= 0f)
            {
                AnnouncementDisplay.Show($"출구 문이 열렸어요! 팀 {RaceRecords.Format(teamSeconds)}", 4f);
                PaintSfx.Instance?.Play2D(PaintSfx.Clip.Whistle, 0.6f);
            }
            else
            {
                AnnouncementDisplay.Show($"물감 병 {poured}/{needed}", 2.5f);
                PaintSfx.Instance?.Play2D(PaintSfx.Clip.SpecialReady, 0.5f);
            }
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void EscapedRpc(float teamSeconds, RpcParams rpcParams)
        {
            _localResult = teamSeconds;
            _goalDirty = true;
            MazeExit.OnEscaped(teamSeconds);
        }

        private static bool InMyZone() => WorldZones.Instance == null || WorldZones.Instance.CurrentKind == ZoneKind.Maze;

        // ───────────────────────── 손도장 ─────────────────────────

        private void UpdateStampInput()
        {
            var locomotion = PlayerLocomotion.Local;
            var zones = WorldZones.Instance;
            if (locomotion == null || NetworkPlayer.Local == null || zones == null || zones.CurrentKind != ZoneKind.Maze) return;
            bool pressed;
            if (locomotion.IsDesktopMode)
            {
                var keyboard = Keyboard.current;
                pressed = keyboard != null && !DesktopMenu.BlocksInput && keyboard.fKey.wasPressedThisFrame;
            }
            else
            {
                var down = OVRInput.Get(ControlSettings.FireTrigger) > 0.6f;
                pressed = down && !_triggerWasDown;
                _triggerWasDown = down;
            }

            if (!pressed || Time.time < _nextStamp) return;
            var eye = Camera.main != null ? Camera.main.transform : null;
            if (eye == null) return;
            if (!Physics.Raycast(eye.position, eye.forward, out var hit, MazeRunRules.StampReach - 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            _nextStamp = Time.time + StampCooldown;
            StampRpc(hit.point, hit.normal);
        }

        [Rpc(SendTo.Server)]
        private void StampRpc(Vector3 point, Vector3 normal, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            var player = FindPlayer(sender);
            if (player == null || player.Head == null || !MazeGrid.TryCell(player.Feet.position, out _)) return;
            if ((player.Head.position - point).sqrMagnitude > MazeRunRules.StampReach * MazeRunRules.StampReach) return;
            var paint = player.GetComponent<PaintPlayerState>();
            var color = paint != null ? paint.ColorIndex : (int)(sender % (ulong)PaintPalette.Count);
            _stampSlot.TryGetValue(sender, out var count);
            _stampSlot[sender] = count + 1;
            // 사람마다 3장 (가장 오래된 것부터 바꿈): 접속 번호로 풀 칸을 나눈다
            var slot = (int)(sender % (StampPool / MazeRunRules.StampsPerPlayer)) * MazeRunRules.StampsPerPlayer + count % MazeRunRules.StampsPerPlayer;
            StampShownRpc(point, normal.normalized, (byte)color, (byte)slot);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void StampShownRpc(Vector3 point, Vector3 normal, byte color, byte slot)
        {
            if (slot >= _stamps.Length) return;
            var stamp = _stamps[slot];
            stamp.position = point + normal * 0.02f;
            var up = Mathf.Abs(normal.y) > 0.9f ? (Camera.main != null ? Vector3.ProjectOnPlane(Camera.main.transform.forward, normal) : Vector3.forward) : Vector3.up;
            stamp.rotation = Quaternion.LookRotation(-normal, up.sqrMagnitude > 1e-4f ? up : Vector3.forward);
            _stampBorn[slot] = Time.time;
            _stampColor[slot] = PaintPalette.Colors[color % PaintPalette.Count];
            stamp.gameObject.SetActive(true);
            if (InMyZone()) PaintSfx.Instance?.Play(PaintSfx.Clip.Splat, point, 0.4f);
        }

        // ───────────────────────── 화면 ─────────────────────────

        private void BuildViews()
        {
            var count = MazeGrid.JarSpotCount;
            _jarViews = new Transform[count];
            _jarRenderers = new Renderer[count];
            for (var i = 0; i < count; i++)
            {
                var go = new GameObject($"Jar_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = _jarMesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = _glow;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _jarViews[i] = go.transform;
                _jarRenderers[i] = r;
                go.SetActive(false);
            }

            _handTexture = HandTexture();
            _stampMaterial = new Material(_glowAdditive) { name = "Maze_Stamp (Instance)" };
            _stampMaterial.SetTexture("_BaseMap", _handTexture);
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            _stamps = new Transform[StampPool];
            _stampBorn = new float[StampPool];
            _stampColor = new Color[StampPool];
            for (var i = 0; i < StampPool; i++)
            {
                var go = new GameObject($"Stamp_{i}", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * StampSize;
                go.GetComponent<MeshFilter>().sharedMesh = quad;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = _stampMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _stamps[i] = go.transform;
                go.SetActive(false);
            }

            // 내가 미로 밖이면 숨겨 둔다 (구역에 들어오면 WorldZones가 켠다)
            var zones = WorldZones.Instance;
            if (zones != null && zones.CurrentKind != ZoneKind.Maze)
            {
                foreach (var r in GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            }
        }

        private void UpdateJarViews()
        {
            var time = Time.time;
            for (var i = 0; i < _jarViews.Length; i++)
            {
                var view = _jarViews[i];
                var visible = i < _jars.Count && (_jars[i].State == (byte)JarState.Floor || _jars[i].State == (byte)JarState.Carried);
                if (view.gameObject.activeSelf != visible) view.gameObject.SetActive(visible);
                if (!visible) continue;
                var jar = _jars[i];
                if (jar.State == (byte)JarState.Carried)
                {
                    var carrier = FindAnyPlayer(jar.Carrier);
                    if (carrier == null || carrier.RightHand == null)
                    {
                        view.gameObject.SetActive(false);
                        continue;
                    }

                    // 내 병은 손에, 남의 병은 그 사람 머리 위에도 보이게 (어둠 속 "병 든 친구" 표시)
                    var hand = carrier.IsOwner ? carrier.RightHand : carrier.Head;
                    view.SetPositionAndRotation(hand.position + (carrier.IsOwner ? hand.rotation * new Vector3(0f, -0.05f, 0.08f) : Vector3.up * 0.45f), Quaternion.identity);
                    view.localScale = Vector3.one * 0.7f;
                }
                else
                {
                    view.SetPositionAndRotation(jar.Position + Vector3.up * (0.35f + Mathf.Sin(time * 2f + i) * 0.06f), Quaternion.Euler(0f, time * 40f + i * 45f, 0f));
                    view.localScale = Vector3.one;
                }

                _block.SetColor("_BaseColor", JarColor(i));
                _jarRenderers[i].SetPropertyBlock(_block);
            }
        }

        // 회색 사무소에서 눈에 띄는 진한 색 8개만 (팔레트 0~7: 빨강·파랑·노랑·초록·보라·주황·청록·분홍). 흰색·검정·갈색은 회색 벽과 구분이 안 된다.
        public static Color JarColor(int index) => PaintPalette.Colors[index % 8];

        private void UpdateDoor()
        {
            var open = DoorOpen;
            if (_doorSign != null) _doorSign.text = open ? "문이 열렸어요! 출구 방으로" : "물감 병을 부어요";
            if (_door != null && _door.activeSelf == open) _door.SetActive(!open);
            for (var i = 0; i < _doorStripes.Length; i++)
            {
                var stripe = _doorStripes[i];
                if (stripe == null) continue;
                var shown = !open && Running && i < _needed.Value;
                if (stripe.gameObject.activeSelf != shown) stripe.gameObject.SetActive(shown);
                if (!shown) continue;
                var pos = stripe.transform.localPosition;
                pos.x = (i - (Needed - 1) * 0.5f) * 0.46f / (MazeGrid.Cell - MazeGrid.WallThickness);
                stripe.transform.localPosition = pos;
                _block.SetColor("_BaseColor", i < _poured.Value ? JarColor(PouredJarIndex(i)) : DoorIdle);
                stripe.SetPropertyBlock(_block);
            }
        }

        // i번째로 부은 병의 번호 (부은 순서를 따로 기록하지 않으므로 부은 병들을 번호 순으로)
        private int PouredJarIndex(int order)
        {
            var seen = 0;
            for (var i = 0; i < _jars.Count; i++)
            {
                if (_jars[i].State != (byte)JarState.Poured) continue;
                if (seen++ == order) return i;
            }

            return order;
        }

        private void UpdateStamps()
        {
            var now = Time.time;
            for (var i = 0; i < _stamps.Length; i++)
            {
                var stamp = _stamps[i];
                if (!stamp.gameObject.activeSelf) continue;
                var age = now - _stampBorn[i];
                if (age > MazeRunRules.StampSeconds)
                {
                    stamp.gameObject.SetActive(false);
                    continue;
                }

                // 찍힐 때 살짝 커지고, 마지막 8초에 흐려진다
                var pop = Mathf.Clamp01(age / 0.12f);
                stamp.localScale = Vector3.one * StampSize * Mathf.Lerp(1.25f, 1f, pop);
                var color = _stampColor[i];
                color.a = Mathf.Clamp01((MazeRunRules.StampSeconds - age) / 8f);
                _block.SetColor("_BaseColor", color);
                stamp.GetComponent<Renderer>().SetPropertyBlock(_block);
            }
        }

        private NetworkPlayer FindAnyPlayer(ulong clientId)
        {
            var obj = NetworkManager.SpawnManager.GetPlayerNetworkObject(clientId);
            return obj != null && obj.TryGetComponent<NetworkPlayer>(out var player) ? player : null;
        }

        // 손도장 (64², 손바닥 타원 + 손가락 4개 + 엄지, 가장자리 부드럽게)
        private static Texture2D HandTexture()
        {
            const int s = 64;
            var texture = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "Maze_HandPrint", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[s * s];
            float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
            {
                var ab = b - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                return (p - (a + ab * t)).magnitude - r;
            }

            for (var y = 0; y < s; y++)
            for (var x = 0; x < s; x++)
            {
                var p = new Vector2((x + 0.5f) / s, (y + 0.5f) / s);
                var palm = new Vector2((p.x - 0.5f) / 0.21f, (p.y - 0.36f) / 0.2f).magnitude - 1f;
                var d = palm * 0.2f;
                d = Mathf.Min(d, Capsule(p, new Vector2(0.36f, 0.5f), new Vector2(0.33f, 0.76f), 0.05f));
                d = Mathf.Min(d, Capsule(p, new Vector2(0.46f, 0.54f), new Vector2(0.45f, 0.86f), 0.052f));
                d = Mathf.Min(d, Capsule(p, new Vector2(0.56f, 0.54f), new Vector2(0.58f, 0.84f), 0.05f));
                d = Mathf.Min(d, Capsule(p, new Vector2(0.65f, 0.48f), new Vector2(0.7f, 0.7f), 0.045f));
                d = Mathf.Min(d, Capsule(p, new Vector2(0.68f, 0.3f), new Vector2(0.84f, 0.45f), 0.055f));
                var a = Mathf.Clamp01(0.5f - d * 40f);
                pixels[x + y * s] = new Color(1f, 1f, 1f, a);
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
