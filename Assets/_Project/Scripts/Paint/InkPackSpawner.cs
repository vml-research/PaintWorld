using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 아레나 잉크 충전팩 (씬에 놓인 NetworkObject):
    ///   - 서버가 아레나 바닥(PaintableSurface, 높이 1.2 m 미만) 랜덤 위치에 최대 6개를 유지한다 (팩끼리 1.5 m 이상).
    ///   - 발이 1 m 안에 들어오면 잉크 +60 (잉크가 가득이면 안 먹음), 그 팩은 10초 뒤 다른 곳에 다시 생긴다.
    ///   - 위치는 NetworkList로 보내고, 각 기기가 통통 튀며 도는 잉크 통을 그린다.
    /// </summary>
    public class InkPackSpawner : NetworkBehaviour
    {
        private const int MaxPacks = 6;
        private const float PickupRadius = 1f;
        private const float InkAmount = 60f;
        private const float RespawnDelay = 10f;
        private const float MinSpacing = 1.5f;
        private const float MaxSurfaceHeight = 1.2f;
        private const float EdgeMargin = 1.5f;

        [SerializeField] private Material _packMaterial;
        [SerializeField] private Material _capMaterial;

        private readonly NetworkList<Vector3> _packs = new NetworkList<Vector3>();
        private readonly List<float> _respawnTimes = new List<float>(); // 서버: 다시 생길 시각
        private readonly List<Transform> _visuals = new List<Transform>();

        public int PackCount => _packs.Count;
        public Vector3 PackAt(int index) => _packs[index];

        public override void OnNetworkSpawn()
        {
            _packs.OnListChanged += OnPacksChanged;
            if (IsServer)
            {
                _packs.Clear();
                _respawnTimes.Clear();
                for (var i = 0; i < MaxPacks; i++)
                {
                    TrySpawnPack();
                }
            }

            RebuildVisuals();
        }

        public override void OnNetworkDespawn()
        {
            _packs.OnListChanged -= OnPacksChanged;
            foreach (var visual in _visuals)
            {
                if (visual != null)
                {
                    Destroy(visual.gameObject);
                }
            }

            _visuals.Clear();
        }

        public override void OnDestroy()
        {
            _packs.Dispose();
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                ServerPickup();
                ServerRespawn();
            }

            // 통통 튀며 돈다
            var bob = Mathf.Sin(Time.time * 3f) * 0.08f;
            var spin = Quaternion.Euler(0f, Time.time * 90f, 0f);
            for (var i = 0; i < _visuals.Count && i < _packs.Count; i++)
            {
                _visuals[i].SetPositionAndRotation(_packs[i] + Vector3.up * (0.35f + bob), spin);
            }
        }

        // ───────────── 서버 ─────────────

        private void ServerPickup()
        {
            for (var p = _packs.Count - 1; p >= 0; p--)
            {
                var pack = _packs[p];
                foreach (var gun in PlayerPaintGun.All)
                {
                    var state = gun.State;
                    var feet = gun.NetPlayer != null ? gun.NetPlayer.Feet : null;
                    if (state == null || feet == null || state.IsDown || state.Ink >= PaintPlayerState.MaxInk)
                    {
                        continue;
                    }

                    var delta = feet.position - pack;
                    if (Mathf.Abs(delta.y) > 1.5f || new Vector2(delta.x, delta.z).sqrMagnitude > PickupRadius * PickupRadius)
                    {
                        continue;
                    }

                    state.ServerAddInk(InkAmount);
                    PickupRpc(RpcTarget.Single(gun.OwnerClientId, RpcTargetUse.Temp));
                    _packs.RemoveAt(p);
                    _respawnTimes.Add(Time.time + RespawnDelay);
                    break;
                }
            }
        }

        private void ServerRespawn()
        {
            for (var i = _respawnTimes.Count - 1; i >= 0; i--)
            {
                if (Time.time >= _respawnTimes[i] && TrySpawnPack())
                {
                    _respawnTimes.RemoveAt(i);
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void PickupRpc(RpcParams rpcParams = default)
        {
            if (IsClient)
            {
                PaintSfx.Instance?.Play2D(PaintSfx.Clip.InkPack, 0.6f);
            }
        }

        // 아레나 안 랜덤 위치에서 아래로 레이를 쏴 칠할 수 있는 낮은 바닥을 찾는다
        private bool TrySpawnPack()
        {
            var arena = PaintArena.Instance;
            if (arena == null || _packs.Count >= MaxPacks)
            {
                return false;
            }

            var center = arena.transform.position;
            var halfX = arena.Size.x / 2f - EdgeMargin;
            var halfZ = arena.Size.z / 2f - EdgeMargin;
            for (var attempt = 0; attempt < 20; attempt++)
            {
                var from = center + new Vector3(Random.Range(-halfX, halfX), 6f, Random.Range(-halfZ, halfZ));
                if (!Physics.Raycast(from, Vector3.down, out var hit, 10f, PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < 0.9f || hit.point.y - center.y > MaxSurfaceHeight ||
                    hit.collider.GetComponent<PaintableSurface>() == null)
                {
                    continue;
                }

                var spaced = true;
                foreach (var other in _packs)
                {
                    if ((other - hit.point).sqrMagnitude < MinSpacing * MinSpacing)
                    {
                        spaced = false;
                        break;
                    }
                }

                if (spaced)
                {
                    _packs.Add(hit.point);
                    return true;
                }
            }

            return false;
        }

        // ───────────── 표시 ─────────────

        private void OnPacksChanged(NetworkListEvent<Vector3> change) => RebuildVisuals();

        private void RebuildVisuals()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return;
            }

            while (_visuals.Count < _packs.Count)
            {
                _visuals.Add(CreateVisual());
            }

            for (var i = 0; i < _visuals.Count; i++)
            {
                var active = i < _packs.Count;
                _visuals[i].gameObject.SetActive(active);
                if (active)
                {
                    _visuals[i].position = _packs[i] + Vector3.up * 0.35f;
                }
            }
        }

        // 잉크 통: 몸통(원기둥) + 뚜껑, 충돌 없음
        private Transform CreateVisual()
        {
            var root = new GameObject("InkPack").transform;
            root.SetParent(transform, false);
            Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0f, 0f), new Vector3(0.3f, 0.2f, 0.3f), _packMaterial);
            Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.18f, 0.03f, 0.18f), _capMaterial);
            Part(root, PrimitiveType.Sphere, new Vector3(0f, 0f, 0.13f), new Vector3(0.12f, 0.12f, 0.06f), _capMaterial);
            return root;
        }

        private static void Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
