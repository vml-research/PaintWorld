using Unity.Netcode;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 같은 휴게실에 둘이 모이면 바로, 혼자면 3초 뒤 길이 보인다. 마지막 사람이 떠나도 잠깐 유지한다.
    /// 화살표는 MazeMap이 지도마다 새로 만든다 (지시서 054a).
    /// </summary>
    public class MazeGuide : NetworkBehaviour
    {
        private readonly NetworkVariable<byte> _lit = new();
        private readonly Signal[] _signals = new Signal[MazeGrid.RefugeCount];

        private struct Signal
        {
            private double? _entered;
            private double _until;

            public bool Update(int count, double now)
            {
                if (count == 0) _entered = null;
                else
                {
                    _entered ??= now;
                    if (count >= 2 || now - _entered.Value >= 3) _until = now + 8;
                }
                return now < _until;
            }
        }

        public override void OnNetworkSpawn()
        {
            System.Array.Clear(_signals, 0, _signals.Length);
            if (IsServer) _lit.Value = 0;
            _lit.OnValueChanged += Show;
            MazeMap.Rebuilt += OnRebuilt;
            Show(0, _lit.Value);
        }

        public override void OnNetworkDespawn()
        {
            _lit.OnValueChanged -= Show;
            MazeMap.Rebuilt -= OnRebuilt;
            Show(0, 0);
        }

        private void OnRebuilt()
        {
            System.Array.Clear(_signals, 0, _signals.Length);
            if (IsServer && IsSpawned) _lit.Value = 0;
            Show(0, IsSpawned ? _lit.Value : (byte)0);
        }

        public void ServerUpdate(int[] counts, double now)
        {
            if (!IsSpawned || !IsServer) return;
            byte mask = 0;
            for (var i = 0; i < _signals.Length; i++)
                if (_signals[i].Update(counts[i], now)) mask |= (byte)(1 << i);
            _lit.Value = mask;
        }

        private void Show(byte previous, byte current)
        {
            var map = MazeMap.Instance;
            if (map == null) return;
            for (var i = 0; i < _signals.Length; i++)
            {
                var trail = map.Trail(i);
                if (trail != null) trail.SetActive((current & (1 << i)) != 0);
            }
        }
    }
}
