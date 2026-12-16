namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 미로 한 판 규칙 (지시서 054a, 엔진 없이 계산 → EditMode MazeRulesTests).
    /// 필요한 병 = 판 시작 때 입구 홀·미로 인원 + 4 (5~8), 지도에 놓는 병 = 필요 + 2 (병 자리 수까지).
    /// </summary>
    public static class MazeRunRules
    {
        public const int MinJars = 5, MaxJars = 8, ExtraJars = 2;
        public const float PickupDistance = 1.1f;
        /// <summary>미로 방이 이만큼 비어 있으면 다음 판 지도를 새로 뽑는다</summary>
        public const float EmptyResetSeconds = 3f;
        public const int CoinsPerPour = 3, CoinsEscape = 10;
        public const int StampsPerPlayer = 3;
        public const float StampSeconds = 40f, StampReach = 9f;

        public static int NeededJars(int players)
        {
            var needed = players + 4;
            return needed < MinJars ? MinJars : needed > MaxJars ? MaxJars : needed;
        }

        public static int PlacedJars(int needed, int spots)
        {
            var placed = needed + ExtraJars;
            return placed > spots ? spots : placed;
        }

        /// <summary>판 시드 (0은 "아직 없음"이라 피한다)</summary>
        public static int NextSeed(int previous, int salt)
        {
            unchecked
            {
                var seed = previous * 1103515245 + 12345 + salt * 7919;
                seed &= 0x7fffffff;
                return seed == 0 || seed == previous ? 1 + (previous & 0xffff) : seed;
            }
        }
    }
}
