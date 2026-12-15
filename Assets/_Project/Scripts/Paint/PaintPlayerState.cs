using JobExperienceWorld.Network;
using JobExperienceWorld.DebugTools;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using Locomotion = JobExperienceWorld.Player.PlayerLocomotion;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감 놀이 플레이어 상태 (플레이어 프리팹, 서버가 값을 정한다):
    ///   - 색: 접속하면 아무도 안 쓰는 색을 받고, 로비 팔레트(RequestColor)로 자유롭게 바꾼다 (같은 색 허용)
    ///   - 무기: 6종(PaintWeapons) 중 하나, 로비 무기 판(RequestWeapon)으로 바꾼다. 처음은 슈터.
    ///   - HP: 맞으면 줄고 3초 동안 안 맞으면 초당 10씩 회복. 다운 1초 뒤 관전석, 3초부터 부활 가능, 10초 뒤 자동 부활(2초 무적)
    ///   - 잉크: 쏠 때마다 줄고, 1초 동안 안 쏘면 초당 5씩 천천히 찬다. 맵의 충전팩(InkPackSpawner)으로 크게 채운다.
    /// 이동은 각 기기 소유라 부활 순간이동은 서버가 소유자에게 RespawnRpc로 시킨다.
    /// 화면이 있는 기기에서는 다른 사람 머리 위 이름표(PaintNameTag)와 내 HUD(PaintHud)를 띄운다.
    /// </summary>
    public class PaintPlayerState : NetworkBehaviour
    {
        public const int MaxHp = 100;
        public const float MaxInk = 100f;
        public const float OwnColorInkMultiplier = 2f;
        public const float SpecialMax = 100f;
        public const int SpecialCellsToFull = 500;
        public const float SpecialPerDown = 15f;
        private const float HpRegenDelay = 3f;
        private const float HpRegenPerSecond = 10f;
        private const float InkRegenDelay = 1f;
        private const float InkRegenPerSecond = 5f;
        public const float DownDuration = 3f;
        public const float AutoRespawnDelay = 10f;
        private const float SpectateDelay = 1f;
        private const float RespawnInvulnerable = 2f;
        private const float DownSplashRadius = 1.6f;
        // 장식 포인트 (지시서 026, 리허설 뒤 조정): 필살기 게이지가 세는 칸 100칸마다 +5, 다운시키면 +10
        public const int PointCellsPerAward = 100;
        public const int PointsPerCellAward = 5;
        public const int PointsPerDown = 10;

        private readonly NetworkVariable<byte> _color = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> _weapon = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // 왜손잡이: 소유자가 정한다 (다른 기기에서 총을 어느 손에 그릴지)
        private readonly NetworkVariable<bool> _leftHanded = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<byte> _hp = new NetworkVariable<byte>(MaxHp, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> _ink = new NetworkVariable<byte>((byte)MaxInk, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _down = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _invulnerable = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<ushort> _downs = new NetworkVariable<ushort>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<byte> _special = new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<double> _specialEndTime = new NetworkVariable<double>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _onOwnColorNet = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        // 이번 접속 동안 번 장식 포인트 (HUD 표시용, 아레나 초기화와 무관)
        private readonly NetworkVariable<ushort> _pointsEarned = new NetworkVariable<ushort>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private double _serverSpecial;
        private int _pointCells;
        private float _nextOwnColorCheck;

        public float Special => _special.Value;
        public bool SpecialReady => _special.Value >= SpecialMax;
        public bool SpecialActive => IsSpawned && NetworkManager != null && NetworkManager.ServerTime.Time < _specialEndTime.Value;
        public double SpecialEndTime => _specialEndTime.Value;
        public float SpecialRemaining => SpecialActive ? (float)(_specialEndTime.Value - NetworkManager.ServerTime.Time) : 0f;
        public bool OnOwnColor => _onOwnColorNet.Value;
        public bool ServerAcceptSpecialShot => IsSpawned && !_down.Value && _specialEndTime.Value > 0 && NetworkManager.ServerTime.Time < _specialEndTime.Value + PaintWeapons.SpecialGrace;

        // 서버 전용: 정확한 값 (네트워크로는 정수로 반올림해 보낸다)
        private float _serverInk = MaxInk;
        private float _serverHp = MaxHp;
        private float _lastDamageTime = -10f;
        private float _lastSpendTime = -10f;
        private float _downUntil;
        private float _spectateAt;
        private float _autoRespawnAt;
        private byte _respawnArea;
        private float _invulnerableUntil;

        private NetworkPlayer _player;
        private DebugCheats _cheats;
        private PaintNameTag _nameTag;
        private PaintHud _hud;
        internal PaintHud Hud => _hud;

        public int ColorIndex => _color.Value;
        public PaintWeaponType Weapon => (PaintWeaponType)_weapon.Value;
        public bool LeftHanded => _leftHanded.Value;
        public int Hp => _hp.Value;
        public float Ink => _ink.Value;
        public bool IsDown => _down.Value;
        public bool IsInvulnerable => _invulnerable.Value;
        public NetworkPlayer NetPlayer => _player;
        public int Downs => _downs.Value;
        public int PointsEarned => _pointsEarned.Value;
        public float DownSince { get; private set; }
        public byte RespawnArea { get; private set; }
        // 결과 칭호 (지시서 053a, 서버만): 이번 라운드에 새로 칠한 칸 (필살기 포함) / 물감 폭풍 중 칠한 칸
        public int RoundCells { get; private set; }
        public int StormCells { get; private set; }

        public static event System.Action<PaintPlayerState, PaintPlayerState, PaintWeaponType> Downed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Downed = null;
        }

        /// <summary>색이 바뀌면 (총·이름표 다시 칠하기)</summary>
        public event System.Action ColorChanged;

        /// <summary>무기가 바뀌면 (손에 든 모양 다시 만들기)</summary>
        public event System.Action WeaponChanged;

        public override void OnNetworkSpawn()
        {
            _player = GetComponent<NetworkPlayer>();
            _cheats = GetComponent<DebugCheats>();
            _color.OnValueChanged += (_, __) => ColorChanged?.Invoke();
            _weapon.OnValueChanged += (_, __) => WeaponChanged?.Invoke();
            _down.OnValueChanged += OnDownChanged;

            if (IsServer)
            {
                _color.Value = (byte)UnusedColor();
                _respawnArea = 0;
            }

            if (IsOwner)
            {
                DownSince = _down.Value ? Time.time : 0f;
                RespawnArea = 0;
                _leftHanded.Value = JobExperienceWorld.Player.ControlSettings.LeftHanded;
                JobExperienceWorld.Player.ControlSettings.Changed += OnControlSettingsChanged;
            }

            if (NetworkVisuals.Renders(this) && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                if (IsOwner)
                {
                    _hud = PaintHud.Create(this);
                }
                else
                {
                    _nameTag = PaintNameTag.Create(this);
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            _down.OnValueChanged -= OnDownChanged;
            JobExperienceWorld.Player.ControlSettings.Changed -= OnControlSettingsChanged;

            if (_nameTag != null)
            {
                Destroy(_nameTag.gameObject);
            }

            if (_hud != null)
            {
                Destroy(_hud.gameObject);
            }
        }

        // 지금 아무도 안 쓰는 색 (모두 쓰면 가장 적게 쓰는 색)
        private int UnusedColor()
        {
            var used = new int[PaintPalette.Count];
            foreach (var gun in PlayerPaintGun.All)
            {
                if (gun.State != null && gun.State != this && gun.State.IsSpawned)
                {
                    used[gun.State.ColorIndex]++;
                }
            }

            var best = 0;
            for (var i = 1; i < used.Length; i++)
            {
                if (used[i] < used[best])
                {
                    best = i;
                }
            }

            return best;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                ServerTick(Time.deltaTime);
            }

            // 데스크톱: C 키로 다음 색, 숫자 1~6으로 무기 (VR은 로비 팔레트·무기 판)
            var keyboard = Keyboard.current;
            if (IsOwner && keyboard != null && Locomotion.Local != null && Locomotion.Local.IsDesktopMode &&
                !JobExperienceWorld.Player.DesktopMenu.BlocksInput)
            {
                if (keyboard.cKey.wasPressedThisFrame)
                {
                    RequestColor((ColorIndex + 1) % PaintPalette.Count);
                }

                for (var i = 0; i < PaintWeapons.Count; i++)
                {
                    if (keyboard[Key.Digit1 + i].wasPressedThisFrame)
                    {
                        RequestWeapon((PaintWeaponType)i);
                    }
                }

                if (IsDown && keyboard.rKey.wasPressedThisFrame)
                {
                    RequestRespawnArea(0);
                    RequestRespawn();
                }

                if (IsDown && keyboard.xKey.wasPressedThisFrame)
                {
                    RequestLeave();
                }
            }
        }

        // ───────────── 서버 ─────────────

        private void ServerTick(float dt)
        {
            if (Time.time >= _nextOwnColorCheck)
            {
                _nextOwnColorCheck = Time.time + 0.25f;
                var feet = _player != null ? _player.Feet : null;
                var own = !_down.Value && feet != null && TurfManager.Instance != null && TurfManager.Instance.ColorAt(feet.position) == ColorIndex;
                if (_onOwnColorNet.Value != own) _onOwnColorNet.Value = own;
            }
            if (_down.Value)
            {
                if (Time.time >= _autoRespawnAt)
                {
                    ServerRespawn(_respawnArea);
                }
                else if (Time.time >= _spectateAt)
                {
                    _spectateAt = float.PositiveInfinity;
                    var arena = PaintArena.Instance;
                    if (arena != null && arena.TryGetSpectatorPoint(out var position, out var rotation))
                    {
                        RespawnRpc(position, rotation);
                    }
                }

                return;
            }

            if (_invulnerable.Value && Time.time >= _invulnerableUntil)
            {
                _invulnerable.Value = false;
            }

            if (_serverHp < MaxHp && Time.time - _lastDamageTime > HpRegenDelay)
            {
                _serverHp = Mathf.Min(MaxHp, _serverHp + HpRegenPerSecond * dt);
                SyncHp();
            }

            var inkMultiplier = OnOwnColor ? OwnColorInkMultiplier : 1f;
            if (_serverInk < MaxInk && Time.time - _lastSpendTime > InkRegenDelay / inkMultiplier)
            {
                // 물감 폭풍(053a): 회복 속도만 ×2 (대기 시간은 그대로)
                var storm = ArenaMatch.StormActive ? ArenaRules.StormInkScale : 1f;
                _serverInk = Mathf.Min(MaxInk, _serverInk + InkRegenPerSecond * inkMultiplier * storm * dt);
                SyncInk();
            }
        }

        /// <summary>서버: 쏠 잉크가 있으면 쓰고 true</summary>
        public bool ServerTrySpendInk(float amount)
        {
            if (_down.Value)
            {
                return false;
            }

            if (_cheats != null && _cheats.InfiniteInk) return true;
            if (_serverInk < amount) return false;

            _serverInk -= amount;
            _lastSpendTime = Time.time;
            SyncInk();
            return true;
        }

        public void ServerAddInk(float amount)
        {
            _serverInk = Mathf.Min(MaxInk, _serverInk + amount);
            SyncInk();
        }

        /// <summary>서버: 라운드 칭호용으로 새로 칠한 칸을 센다 (필살기 중에도 센다).</summary>
        public void ServerAddRoundCells(int cells, bool storm)
        {
            if (!IsServer || cells <= 0) return;
            RoundCells += cells;
            if (storm) StormCells += cells;
        }

        public void ServerResetRoundStats()
        {
            RoundCells = StormCells = 0;
        }

        public void ServerAddSpecialCells(int cells)
        {
            // 포인트도 게이지와 같은 칸을 센다 (필살기 중에는 둘 다 안 참)
            if (IsServer && !SpecialActive && cells > 0)
            {
                _pointCells += cells;
                for (; _pointCells >= PointCellsPerAward; _pointCells -= PointCellsPerAward) ServerAddPoints(PointsPerCellAward);
            }
            ServerAddSpecial((double)Mathf.Max(0, cells) * SpecialMax / SpecialCellsToFull);
        }

        /// <summary>장식 포인트 적립: HUD 값을 올리고 캐릭터 서버로 보낼 몫에 더한다. 캐릭터 없이 입장했으면 안 쌓는다. reason = 적립 사유 (레이스는 "race").</summary>
        public bool ServerAddPoints(int amount, string reason = "arena")
        {
            if (!IsServer || _player == null) return false;
            // 적립을 받은 경우만 HUD에 올린다 (캐릭터 없이 입장·PC 번호 범위 밖은 안 쌓음)
            if (!JobExperienceWorld.Server.PointsReporter.Add(_player.CharacterId, amount, reason)) return false;
            _pointsEarned.Value = (ushort)Mathf.Min(ushort.MaxValue, _pointsEarned.Value + amount);
            return true;
        }

        private void ServerAddSpecial(double amount)
        {
            if (!IsServer || SpecialActive) return;
            _serverSpecial = System.Math.Min(SpecialMax, _serverSpecial + amount);
            _special.Value = (byte)System.Math.Floor(_serverSpecial + 0.000001);
        }

        public bool ServerTryStartSpecial(float duration)
        {
            if (!IsServer || !SpecialReady || IsDown || SpecialActive || duration <= 0f) return false;
            _serverSpecial = 0f;
            _special.Value = 0;
            _specialEndTime.Value = NetworkManager.ServerTime.Time + duration;
            return true;
        }

        private float _pendingDamage; // 아직 날아가는 공의 데미지 (다운 예측용)

        /// <summary>서버: 공이 날아가는 동안 데미지를 예약한다. 이 공으로 다운될 것 같으면 true (데미지 숫자 표시용 예측).
        /// 도착할 때 반드시 ServerReleaseDamage로 푼다.</summary>
        public bool ServerReserveDamage(int amount)
        {
            var before = _serverHp - _pendingDamage;
            _pendingDamage += amount;
            return IsServer && !_down.Value && !_invulnerable.Value && !(_cheats != null && _cheats.God) &&
                   before > 0f && before - amount <= 0f;
        }

        public void ServerReleaseDamage(int amount) => _pendingDamage = Mathf.Max(0f, _pendingDamage - amount);

        /// <summary>서버: 맞았다. 다운되면 true (쏜 사람 색으로 바닥에 크게 터진다).</summary>
        public bool ServerDamage(int amount, PlayerPaintGun attacker)
        {
            if (!IsServer || _down.Value || _invulnerable.Value || attacker == null || (_cheats != null && _cheats.God))
            {
                return false;
            }

            _serverHp = Mathf.Max(0f, _serverHp - amount);
            _lastDamageTime = Time.time;
            SyncHp();
            if (_serverHp > 0f)
            {
                return false;
            }

            ServerGoDown(attacker);
            return true;
        }

        private void ServerGoDown(PlayerPaintGun attacker)
        {
            _specialEndTime.Value = 0;
            _onOwnColorNet.Value = false;
            _down.Value = true;
            _downUntil = Time.time + DownDuration;
            _spectateAt = Time.time + SpectateDelay;
            _autoRespawnAt = Time.time + AutoRespawnDelay;
            if (TurfManager.Instance != null && _player != null && _player.Feet != null)
            {
                TurfManager.Instance.ServerPaint(_player.Feet.position + Vector3.up * 0.05f, Vector3.up, DownSplashRadius, attacker != null ? attacker.ColorIndex : ColorIndex, 0f);
            }

            if (attacker != null && attacker.State != null && attacker.State != this)
            {
                var state = attacker.State;
                if (state._downs.Value < ushort.MaxValue) state._downs.Value++;
                var before = state._special.Value;
                state.ServerAddSpecial(SpecialPerDown);
                var coins = state.ServerAddPoints(PointsPerDown) ? PointsPerDown : 0;
                DownFeedRpc(attacker.NetworkObjectId, (byte)attacker.Weapon, (byte)coins, (byte)(state._special.Value - before));
            }
        }

        public void ServerDebugFillSpecial()
        {
            if (!IsServer || SpecialActive) return;
            _serverSpecial = SpecialMax;
            _special.Value = (byte)SpecialMax;
        }

        public void ServerDebugDown()
        {
            if (!IsServer || _down.Value) return;
            _serverHp = 0f;
            SyncHp();
            ServerGoDown(null);
        }

        public void ServerDebugRespawn()
        {
            if (IsServer && _down.Value) ServerRespawn(_respawnArea);
        }

        public void ServerResetDowns()
        {
            if (IsServer)
            {
                _downs.Value = 0;
                _serverSpecial = 0f;
                _special.Value = 0;
                _specialEndTime.Value = 0;
            }
        }

        /// <summary>서버: 라운드 카운트다운 시작 (ArenaMatch). 다운 해제·HP·잉크 가득, 부활 위치로.</summary>
        public void ServerRoundStart() => ServerRespawn(_respawnArea);

        /// <summary>서버: 라운드가 끝나면 진행 중인 필살기를 끊는다.</summary>
        public void ServerEndSpecial()
        {
            if (IsServer) _specialEndTime.Value = 0;
        }

        private void ServerRespawn(byte area)
        {
            var arena = PaintArena.Instance;
            if (arena == null || !arena.TryGetRespawnPoint(area, out var position, out var rotation))
            {
                return;
            }

            RespawnRpc(position, rotation, true);
            _serverHp = MaxHp;
            _serverInk = MaxInk;
            SyncHp();
            SyncInk();
            _down.Value = false;
            _invulnerable.Value = true;
            _invulnerableUntil = Time.time + RespawnInvulnerable;
        }

        // 네트워크로는 정수로 (바뀔 때만 보내진다)
        private void SyncHp() => _hp.Value = (byte)Mathf.CeilToInt(_serverHp);
        private void SyncInk() => _ink.Value = (byte)Mathf.FloorToInt(_serverInk);

        // ───────────── 색 고르기 ─────────────

        public void RequestColor(int color) => RequestColorRpc((byte)color);

        public void RequestWeapon(PaintWeaponType weapon) => RequestWeaponRpc((byte)weapon);

        public void RequestRespawnArea(byte area)
        {
            if (IsOwner && area <= 2)
            {
                RespawnArea = area;
                RequestRespawnAreaRpc(area);
            }
        }

        public void RequestRespawn() => RequestRespawnRpc();
        public void RequestLeave() => RequestLeaveRpc();

        [Rpc(SendTo.Server)]
        private void RequestRespawnAreaRpc(byte area, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId && area <= 2)
            {
                _respawnArea = area;
            }
        }

        [Rpc(SendTo.Server)]
        private void RequestRespawnRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId && _down.Value && Time.time >= _downUntil)
            {
                ServerRespawn(_respawnArea);
            }
        }

        [Rpc(SendTo.Server)]
        private void RequestLeaveRpc(RpcParams rpcParams = default)
        {
            var arena = PaintArena.Instance;
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !_down.Value || arena == null)
            {
                return;
            }

            RespawnRpc(arena.ExitPoint, arena.ExitRotation);
            _serverHp = MaxHp;
            _serverInk = MaxInk;
            SyncHp();
            SyncInk();
            _down.Value = false;
            _invulnerable.Value = false;
        }

        [Rpc(SendTo.Everyone)]
        private void DownFeedRpc(ulong attackerObjectId, byte weapon, byte coins, byte special)
        {
            if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(attackerObjectId, out var attackerObject) &&
                attackerObject.TryGetComponent<PaintPlayerState>(out var attacker))
            {
                Downed?.Invoke(attacker, this, (PaintWeaponType)weapon);
                if (IsOwner && _hud != null) _hud.ShowDown(attacker, false, 0, 0);
                if (attacker.IsOwner)
                {
                    if (attacker._hud != null) attacker._hud.ShowDown(this, true, coins, special);
                    attacker.GetComponent<PlayerPaintGun>()?.Vibrate(0.8f, 0.2f);
                }
            }

            PaintSfx.Instance?.Play(PaintSfx.Clip.Down, _player != null && _player.Feet != null ? _player.Feet.position : transform.position, 0.8f);
        }

        [Rpc(SendTo.Server)]
        private void RequestWeaponRpc(byte weapon, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId && weapon < PaintWeapons.Count && !SpecialActive)
            {
                _weapon.Value = weapon;
            }
        }

        [Rpc(SendTo.Server)]
        private void RequestColorRpc(byte color, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId == OwnerClientId && color < PaintPalette.Count && !SpecialActive)
            {
                _color.Value = color;
            }
        }

        // ───────────── 소유자 ─────────────

        [Rpc(SendTo.Owner)]
        private void RespawnRpc(Vector3 position, Quaternion rotation, bool respawn = false)
        {
            var locomotion = Locomotion.Local;
            if (locomotion != null)
            {
                locomotion.TeleportTo(position, rotation);
            }

            if (respawn)
            {
                PaintSfx.Instance?.Play2D(PaintSfx.Clip.Respawn, 0.6f);
                StartCoroutine(VibrateControllers(0.3f, 0.1f, JobExperienceWorld.Player.ControlSettings.OffController));
            }
        }

        private void OnControlSettingsChanged()
        {
            if (IsSpawned && IsOwner)
            {
                _leftHanded.Value = JobExperienceWorld.Player.ControlSettings.LeftHanded;
            }
        }

        private void OnDownChanged(bool previous, bool current)
        {
            if (IsOwner && current)
            {
                DownSince = Time.time;
                StartCoroutine(VibrateControllers(0.8f, 0.2f, OVRInput.Controller.Touch));
            }

            if (_hud != null)
            {
                _hud.SetDown(current);
            }
        }

        private System.Collections.IEnumerator VibrateControllers(float amplitude, float duration, OVRInput.Controller controller)
        {
            if (Locomotion.Local == null || Locomotion.Local.IsDesktopMode)
            {
                yield break;
            }

            OVRInput.SetControllerVibration(0.4f, amplitude, controller);
            yield return new WaitForSeconds(duration);
            OVRInput.SetControllerVibration(0f, 0f, controller);
        }
    }
}
