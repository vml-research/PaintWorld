using JobExperienceWorld.Network;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Player;
using UnityEngine;

namespace JobExperienceWorld.DebugTools
{
    public static class DebugTeleports
    {
        public readonly struct Destination
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly float Yaw;
            public Destination(string name, Vector3 position, float yaw) { Name = name; Position = position; Yaw = yaw; }
        }

        public static readonly Destination[] All =
        {
            new Destination("광장", new Vector3(0, 0, 0), 0),
            new Destination("마을", new Vector3(19, 0, 0), 90),
            new Destination("정원 공원", new Vector3(0, 0, 26), 0),
            new Destination("아레나 입구", JobExperienceWorld.World.WorldLayout.HubGatePoint, 270),
            new Destination("아레나 로비", JobExperienceWorld.World.WorldLayout.ArenaHallPoint, JobExperienceWorld.World.WorldLayout.ArenaHallYaw),
            new Destination("전시관", new Vector3(0, 0, -30), 180),
            new Destination("포토존", new Vector3(25, 0, 13.5f), 330),
            new Destination("호수 다리", new Vector3(40, 0.16f, 34), 0),
            new Destination("레이스 출발", JobExperienceWorld.World.WorldLayout.RaceHallPoint, JobExperienceWorld.World.WorldLayout.RaceHallYaw)
        };

        public static bool TryTeleport(int index)
        {
            if (!DebugFlags.Enabled || index < 0 || index >= All.Length || PlayerLocomotion.Local == null) return false;
            var state = NetworkPlayer.Local != null ? NetworkPlayer.Local.GetComponent<PaintPlayerState>() : null;
            if (state != null && state.IsDown)
            {
                Debug.LogWarning("[DebugTeleports] 다운 중에는 순간이동할 수 없습니다.");
                return false;
            }

            var destination = All[index];
            PlayerLocomotion.Local.TeleportTo(destination.Position + Vector3.up, Quaternion.Euler(0, destination.Yaw, 0));
            return true;
        }
    }
}
