using JobExperienceWorld.Network;
using JobExperienceWorld.Paint;
using Unity.Netcode;
using UnityEngine;

namespace JobExperienceWorld.DebugTools
{
    public class DebugCheats : NetworkBehaviour
    {
        private readonly NetworkVariable<bool> _god = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _infiniteInk = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private PaintPlayerState _state;
        private NetworkPlayer _player;

        public bool God => _god.Value;
        public bool InfiniteInk => _infiniteInk.Value;

        public override void OnNetworkSpawn()
        {
            _state = GetComponent<PaintPlayerState>();
            _player = GetComponent<NetworkPlayer>();
        }

        public void RequestGod(bool on) { if (IsOwner && IsSpawned) SetGodRpc(on); }
        public void RequestInfiniteInk(bool on) { if (IsOwner && IsSpawned) SetInfiniteInkRpc(on); }
        public void RequestSelfDown() { if (IsOwner && IsSpawned) SelfDownRpc(); }
        public void RequestInstantRespawn() { if (IsOwner && IsSpawned) InstantRespawnRpc(); }
        public void RequestFillSpecial() { if (IsOwner && IsSpawned) FillSpecialRpc(); }

        [Rpc(SendTo.Server)]
        private void FillSpecialRpc(RpcParams rpcParams = default)
        {
            if (Allows(rpcParams, nameof(FillSpecialRpc))) _state?.ServerDebugFillSpecial();
        }

        private bool Allows(RpcParams rpcParams, string name)
        {
            var sender = rpcParams.Receive.SenderClientId;
            if (sender == OwnerClientId && DebugFlags.ServerAllowsCheats(NetworkManager)) return true;
            Debug.LogWarning($"[DebugCheats] 거절: client {sender} {name}");
            return false;
        }

        [Rpc(SendTo.Server)]
        private void SetGodRpc(bool on, RpcParams rpcParams = default)
        {
            if (Allows(rpcParams, nameof(SetGodRpc))) _god.Value = on;
        }

        [Rpc(SendTo.Server)]
        private void SetInfiniteInkRpc(bool on, RpcParams rpcParams = default)
        {
            if (Allows(rpcParams, nameof(SetInfiniteInkRpc))) _infiniteInk.Value = on;
        }

        [Rpc(SendTo.Server)]
        private void SelfDownRpc(RpcParams rpcParams = default)
        {
            if (!Allows(rpcParams, nameof(SelfDownRpc))) return;
            if (_state != null && !_state.IsDown && _player != null && _player.Feet != null &&
                PaintArena.Instance != null && PaintArena.Instance.Contains(_player.Feet.position)) _state.ServerDebugDown();
        }

        [Rpc(SendTo.Server)]
        private void InstantRespawnRpc(RpcParams rpcParams = default)
        {
            if (!Allows(rpcParams, nameof(InstantRespawnRpc))) return;
            if (_state != null && _state.IsDown) _state.ServerDebugRespawn();
        }
    }
}
