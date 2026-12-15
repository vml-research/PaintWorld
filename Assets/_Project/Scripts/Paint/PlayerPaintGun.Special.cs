using JobExperienceWorld.Network;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using Controls = JobExperienceWorld.Player.ControlSettings;
using Locomotion = JobExperienceWorld.Player.PlayerLocomotion;

namespace JobExperienceWorld.Paint
{
    public partial class PlayerPaintGun
    {
        private float _specialFlashUntil;
        private PaintSpecialPrompt _specialPrompt;
        private readonly RaycastHit[] _rainHits = new RaycastHit[16];

        // credit = false: 필살기 끝난 뒤 착지하는 물감 비·폭탄 비가 다음 필살기 게이지를 채우지 않게 한다.
        private void ServerPaintSurface(Vector3 point, Vector3 normal, float radius, float delay, int color = -1, bool credit = true)
        {
            var turf = TurfManager.Instance;
            if (turf == null) return;
            // 물감 폭풍(053a): 남은 60초부터 칠하기 반지름 ×1.5
            var storm = ArenaMatch.StormActive;
            if (storm) radius *= ArenaRules.StormPaintScale;
            var cells = turf.ServerPaint(point, normal, radius, color < 0 ? ColorIndex : color, delay);
            _state?.ServerAddRoundCells(cells, storm);
            if (credit) _state?.ServerAddSpecialCells(cells);
        }

        private void UpdateSpecialInput(bool inArena)
        {
            if (_state == null) return;
            if (_specialPrompt == null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                _specialPrompt = PaintSpecialPrompt.Create(this);
            if (!inArena || _state.IsDown || _state.SpecialActive || _muzzle == null || !ArenaMatch.CanFire) return;
            var desktop = Locomotion.Local != null && Locomotion.Local.IsDesktopMode;
            var pressed = desktop ? Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame : OVRInput.GetDown(Controls.SpecialButton);
            if (!pressed) return;
            if (!_state.SpecialReady)
            {
                _specialPrompt?.Deny();
                return;
            }
            ThrowDirection(out var origin, out var direction);
            // 폭탄 비는 첫 포물선의 착지점을 두 번째 벡터로 보낸다.
            if (Weapon == PaintWeaponType.Bomb)
            {
                if (!Trace(origin, direction * Spec.Speed, Spec, out var hit, out _)) return;
                direction = hit.point;
            }
            StartSpecialRpc(origin, direction);
        }

        [Rpc(SendTo.Server)]
        private void StartSpecialRpc(Vector3 aimOrigin, Vector3 aimDirection, RpcParams rpcParams = default)
        {
            var arena = PaintArena.Instance;
            if (rpcParams.Receive.SenderClientId != OwnerClientId || !ServerCanAct(arena) || _state == null ||
                _player.Head == null || !IsFinite(aimOrigin) || !IsFinite(aimDirection) ||
                Vector3.Distance(aimOrigin, _player.Head.position) > MaxMuzzleDistanceFromHead) return;
            var weapon = Weapon;
            var point = _player.Feet.position;
            if (weapon == PaintWeaponType.Bomb)
            {
                if (Vector3.Distance(aimDirection, _player.Head.position) > 25f || !arena.Contains(aimDirection)) return;
                point = aimDirection;
            }
            else if (aimDirection.sqrMagnitude < 0.5f) return;
            if (!_state.ServerTryStartSpecial(PaintWeapons.SpecialDuration(weapon))) return;
            var seed = (ushort)Random.Range(0, ushort.MaxValue + 1);
            var endTime = _state.SpecialEndTime;
            var startTime = endTime - PaintWeapons.SpecialDuration(weapon);
            SpecialStartedRpc(TurfManager.Generation, (byte)weapon, point, seed, startTime);
            if (weapon == PaintWeaponType.Shooter || weapon == PaintWeaponType.Bomb)
                StartCoroutine(ServerRain(weapon, point, seed, startTime, endTime));
            else if (weapon == PaintWeaponType.Mop)
            {
                _hasServerSwing = false;
                StartCoroutine(ServerMopSpecial(startTime, endTime));
            }
        }

        // 자연 종료 뒤 이미 떨어지는 방울은 착지한다. 다운·초기화·다음 시전은 이전 방울을 취소한다.
        private bool SpecialSessionValid(double endTime) => IsSpawned && _state != null && !_state.IsDown &&
            _state.SpecialEndTime == endTime && ServerCanAct(PaintArena.Instance);

        private static Vector3 RainOffset(System.Random random, float radius)
        {
            var angle = (float)random.NextDouble() * Mathf.PI * 2f;
            var distance = Mathf.Sqrt((float)random.NextDouble()) * radius;
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
        }

        // 물감 비는 시전자를 따라다닌다(방울마다 그때 발 위치). 폭탄 비는 조준한 곳에 고정.
        private Vector3 RainCenter(bool bomb, Vector3 point) => bomb ? point : _player.Feet.position;

        internal bool RainLanding(PaintWeaponType weapon, Vector3 center, System.Random random,
            out Vector3 origin, out RaycastHit hit, out float flight)
        {
            var bomb = weapon == PaintWeaponType.Bomb;
            var height = bomb ? PaintWeapons.SpecialBombHeight : PaintWeapons.SpecialRainHeight;
            origin = center + RainOffset(random, bomb ? PaintWeapons.SpecialBombRadius : PaintWeapons.SpecialRainRadius) + Vector3.up * height;
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, _rainHits, height + 12f, PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore);
            hit = default;
            var found = false;
            for (var i = 0; i < count; i++)
            {
                if (_rainHits[i].collider is CharacterController || (found && _rainHits[i].distance >= hit.distance)) continue;
                hit = _rainHits[i];
                found = true;
            }
            flight = found ? Mathf.Sqrt(2f * Mathf.Max(0f, origin.y - hit.point.y) / PaintWeapons.SpecialDropGravity) : 0f;
            return found;
        }

        private IEnumerator ServerRain(PaintWeaponType weapon, Vector3 point, ushort seed, double startTime, double endTime)
        {
            var color = ColorIndex;
            var random = new System.Random(seed);
            var bomb = weapon == PaintWeaponType.Bomb;
            var count = bomb ? PaintWeapons.SpecialBombCount : PaintWeapons.SpecialRainDrops;
            var interval = bomb ? PaintWeapons.SpecialBombInterval : PaintWeapons.SpecialRainInterval;
            for (var i = 0; i < count; i++)
            {
                while (NetworkManager.ServerTime.Time < startTime + i * interval)
                {
                    if (!SpecialSessionValid(endTime)) yield break;
                    yield return null;
                }
                if (!SpecialSessionValid(endTime)) yield break;
                if (RainLanding(weapon, RainCenter(bomb, point), random, out _, out var hit, out var flight))
                    StartCoroutine(ServerRainImpact(bomb, hit.point, hit.normal, startTime + i * interval + flight, endTime, seed, color));
            }
        }

        private IEnumerator ServerRainImpact(bool bomb, Vector3 point, Vector3 normal, double arrival, double endTime, ushort seed, int color)
        {
            while (NetworkManager.ServerTime.Time < arrival)
            {
                if (!SpecialSessionValid(endTime)) yield break;
                yield return null;
            }
            if (!SpecialSessionValid(endTime)) yield break;
            var arena = PaintArena.Instance;
            if (bomb) ServerExplode(arena, point, normal, 0f, seed, color, false);
            else
            {
                ServerPaintSurface(point, normal, 1f, 0f, color, false);
                ServerSpecialAreaDamage(arena, point, 1f, PaintWeapons.SpecialRainDamage, false, color);
            }
        }

        private IEnumerator ServerMopSpecial(double startTime, double endTime)
        {
            var nextTick = startTime;
            while (SpecialSessionValid(endTime) && NetworkManager.ServerTime.Time < endTime)
            {
                if (NetworkManager.ServerTime.Time >= nextTick)
                {
                    nextTick += PaintWeapons.SpecialMopInterval;
                    var feet = _player.Feet.position;
                    for (var i = 0; i < 4; i++)
                    {
                        var angle = (float)(NetworkManager.ServerTime.Time - startTime) * Mathf.PI * 3f + i * Mathf.PI / 2f;
                        var point = feet + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * PaintWeapons.SpecialMopRadius;
                        if (Physics.Raycast(point + Vector3.up, Vector3.down, out var hit, 2f, PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore))
                            ServerPaintSurface(hit.point, hit.normal, PaintWeapons.MopPaintRadius, 0f);
                    }
                    ServerSpecialAreaDamage(PaintArena.Instance, feet, PaintWeapons.SpecialMopRadius, PaintWeapons.SpecialMopDamage, true);
                }
                yield return null;
            }
        }

        private void ServerSpecialAreaDamage(PaintArena arena, Vector3 point, float radius, int damage, bool cooldown, int color = -1)
        {
            Physics.SyncTransforms();
            foreach (var target in All)
            {
                if (!IsValidTarget(arena, target) || target._state == null || target._state.IsDown) continue;
                if (cooldown && _meleeHitTimes.TryGetValue(target.OwnerClientId, out var last) && Time.time - last < MeleeTargetCooldown) continue;
                var part = target._hitboxes.NearestPart(point, out var closest, out var distance);
                if (part < 0 || distance > radius) continue;
                if (cooldown) _meleeHitTimes[target.OwnerClientId] = Time.time;
                var normal = point - closest;
                ServerApplyHit(target, part, closest, normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.up, damage, 0f, 0, NoPellet, color);
            }
        }

        [Rpc(SendTo.Everyone)]
        private void SpecialStartedRpc(uint generation, byte weapon, Vector3 point, ushort seed, double startTime)
        {
            if (generation != TurfManager.Generation) return;
            if (!NetworkVisuals.Renders(this) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            _specialFlashUntil = Time.time + 0.5f;
            PaintSpecialFx.Instance?.OnSpecialStarted(this, (PaintWeaponType)weapon, point, seed, startTime);
            if (IsOwner)
            {
                Vibrate(0.8f, 0.3f);
                if (_specialPrompt == null) _specialPrompt = PaintSpecialPrompt.Create(this);
                _specialPrompt?.OnSpecialStarted((PaintWeaponType)weapon);
            }
            else PaintSfx.Instance?.Play(PaintSfx.Clip.SpecialStart, point, 0.7f);
            if ((PaintWeaponType)weapon == PaintWeaponType.Shooter || (PaintWeaponType)weapon == PaintWeaponType.Bomb)
                StartCoroutine(ShowRain((PaintWeaponType)weapon, point, seed, startTime));
        }

        private IEnumerator ShowRain(PaintWeaponType weapon, Vector3 point, ushort seed, double startTime)
        {
            var generation = TurfManager.Generation;
            var color = ColorIndex;
            var random = new System.Random(seed);
            var bomb = weapon == PaintWeaponType.Bomb;
            var count = bomb ? PaintWeapons.SpecialBombCount : PaintWeapons.SpecialRainDrops;
            var interval = bomb ? PaintWeapons.SpecialBombInterval : PaintWeapons.SpecialRainInterval;
            var endTime = startTime + PaintWeapons.SpecialDuration(weapon);
            for (var i = 0; i < count; i++)
            {
                while (NetworkManager.ServerTime.Time < startTime + i * interval)
                {
                    if (generation != TurfManager.Generation || !IsSpecialVisualSessionValid(endTime)) yield break;
                    yield return null;
                }
                if (generation != TurfManager.Generation || !IsSpecialVisualSessionValid(endTime)) yield break;
                if (!RainLanding(weapon, RainCenter(bomb, point), random, out var origin, out _, out var flight)) continue;
                var age = (float)(NetworkManager.ServerTime.Time - (startTime + i * interval));
                if (age >= flight) continue;
                var spec = PaintWeapons.Get(weapon).Copy();
                spec.Gravity = PaintWeapons.SpecialDropGravity;
                spec.MaxFlight = flight;
                spec.Speed = 0f;
                if (bomb) spec.BallRadius *= 1.6f;
                PaintArena.Instance?.SpawnProjectile(OwnerClientId, seed, (byte)i, origin, Vector3.zero, spec, color, _hitboxes,
                    flight, true, false, Mathf.Max(0f, age), this, endTime, stretch: bomb ? 1f : 2.5f);
            }
        }

        internal bool IsSpecialVisualSessionValid(double endTime) => IsSpawned && isActiveAndEnabled && _state != null && !_state.IsDown &&
            _player != null && _player.Feet != null && PaintArena.Instance != null && PaintArena.Instance.Contains(_player.Feet.position) &&
            (System.Math.Abs(_state.SpecialEndTime - endTime) < 0.00001 || Time.time < _specialFlashUntil);

    }
}
