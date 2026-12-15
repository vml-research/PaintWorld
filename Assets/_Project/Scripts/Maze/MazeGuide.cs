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
        private Signal _lantern, _bell;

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
            _lantern = _bell = default;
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
            _lantern = _bell = default;
            Show(0, IsSpawned ? _lit.Value : (byte)0);
        }

        public void ServerUpdate(int lantern, int bell, double now)
        {
            if (!IsSpawned || !IsServer) return;
            _lit.Value = (byte)((_lantern.Update(lantern, now) ? 1 : 0) |
                                (_bell.Update(bell, now) ? 2 : 0));
        }

        private void Show(byte previous, byte current)
        {
            var map = MazeMap.Instance;
            if (map == null) return;
            for (var i = 0; i < 2; i++)
            {
                var trail = map.Trail(i);
                if (trail != null) trail.SetActive((current & (1 << i)) != 0);
            }
        }
    }
}
