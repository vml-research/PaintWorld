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
    }
}
