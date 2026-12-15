using UnityEngine;

namespace JobExperienceWorld.World
{
    /// <summary>
    /// 월드 배치 상수 (WorldBuilder와 런타임 코드가 같이 쓴다).
    /// 물감총 경기장 방은 광장 옆(아레나 중심 x −40) 좌표로 지은 뒤 통째로 ArenaShift만큼 옮긴다 → 아레나 중심 x −600.
    /// 광장 바깥 잔디 고리(중심에서 350 m)·먼 산(230~260 m)보다 멀어 서로 보이지 않는다.
    /// </summary>
    public static class WorldLayout
    {
        public static readonly Vector3 ArenaShift = new Vector3(-560f, 0f, 0f);

        /// <summary>방 입구 홀 (경기장 쪽 도착 지점, 아레나 문 쪽 = 서쪽을 본다)</summary>
        public static readonly Vector3 ArenaHallPoint = new Vector3(-20.25f, 0.05f, 0f) + ArenaShift;
        public const float ArenaHallYaw = 270f;

        /// <summary>광장 쪽 입구 앞 (광장 쪽 = 동쪽을 본다)</summary>
        public static readonly Vector3 HubGatePoint = new Vector3(-18.5f, 0.05f, 0f);
        public const float HubGateYaw = 90f;

        // 장애물 레이스 방 (지시서 024): 원점 근처 좌표(코스는 +x 방향)로 지은 뒤 RaceShift만큼 옮긴다.
        public static readonly Vector3 RaceShift = new Vector3(0f, 0f, 600f);
        /// <summary>레이스 방 출발 홀 (코스 = 동쪽을 본다)</summary>
        public static readonly Vector3 RaceHallPoint = new Vector3(-8f, 0.05f, 0f) + RaceShift;
        public const float RaceHallYaw = 90f;
        /// <summary>광장 쪽 레이스 입구 앞 (아레나 입구 남쪽, 광장 쪽 = 동쪽을 본다)</summary>
        public static readonly Vector3 RaceGatePoint = new Vector3(-18.5f, 0.05f, -10f);
        public const float RaceGateYaw = 90f;

        // 공포 미로 (지시서 025): 광장 입구는 아레나 입구 북쪽 (x −22, z 10), 방은 미로 남서 모서리 = 원점 좌표로 지은 뒤 x +600.
        public static readonly Vector3 MazeShift = new Vector3(600f, 0f, 0f);
        /// <summary>미로 입구 홀 (미로 = 북쪽을 본다)</summary>
        public static readonly Vector3 MazeHallPoint = new Vector3(4.5f, 0.05f, -6f) + MazeShift;
        public const float MazeHallYaw = 0f;
        public static readonly Vector3 MazeGatePoint = new Vector3(-18.5f, 0.05f, 10f);
        public const float MazeGateYaw = 90f;

        /// <summary>운영자 "구역으로 보내기"의 도착 지점. 광장·아직 없는 방은 false (광장은 스폰 지점을 쓴다).</summary>
        public static bool HallOf(ZoneKind kind, out Vector3 point, out float yaw)
        {
            switch (kind)
            {
                case ZoneKind.Arena:
                    point = ArenaHallPoint;
                    yaw = ArenaHallYaw;
                    return true;
                case ZoneKind.Race:
                    point = RaceHallPoint;
                    yaw = RaceHallYaw;
                    return true;
                case ZoneKind.Maze:
                    point = MazeHallPoint;
                    yaw = MazeHallYaw;
                    return true;
                default:
                    point = default;
                    yaw = 0f;
                    return false;
            }
        }
    }
}
