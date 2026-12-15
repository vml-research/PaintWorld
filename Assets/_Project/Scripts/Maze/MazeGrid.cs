using System.Collections.Generic;
using JobExperienceWorld.World;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 공포 미로 칸 구조 (지시서 025). 고정 시드라 빌더(벽 메쉬)와 런타임(귀신 길찾기)이 같은 미로를 만든다.
    /// 칸 번호 = x + z × Size. 방 좌표(원점 = 미로 남서 모서리)로 짓고 WorldLayout.MazeShift만큼 옮긴다.
    /// 입구 = 칸 (0, 0)의 남쪽, 출구 = 칸 (Size−1, Size−1)의 북쪽.
    /// </summary>
    public sealed class MazeGrid
    {
        public const int Size = 13;
        public const float Cell = 4.2f;
        public const float WallHeight = 3.4f;
        public const float WallThickness = 0.3f;
        public const float Extent = Size * Cell;
        public const int LanternHall = 2 + 5 * Size, BellHall = 5 + 11 * Size;
        public static bool IsRefuge(int cell) => cell == LanternHall || cell == BellHall;
        public static bool InHall(int cell, int center) =>
            Mathf.Abs(X(cell) - X(center)) <= 1 && Mathf.Abs(Z(cell) - Z(center)) <= 1;
        public const int Entrance = 0;
        public const int Exit = Size * Size - 1;
        private const int Seed = 2025;
        private const double LoopChance = 0.35; // 막다른 길을 뚫어 고리를 만드는 비율 (귀신을 돌아서 피할 수 있게)

        private static MazeGrid _shared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _shared = null;

        /// <summary>한 번 생성한 격자를 벽 배치와 길찾기가 공유한다.</summary>
        public static MazeGrid Shared => _shared ??= new MazeGrid();

        // _east[c]: 칸 c와 동쪽 칸 사이가 뚫림, _north[c]: 북쪽 칸 사이가 뚫림
        private readonly bool[] _east = new bool[Size * Size];
        private readonly bool[] _north = new bool[Size * Size];
        private readonly Queue<int> _queue = new Queue<int>();

        private MazeGrid()
        {
            var random = new System.Random(Seed);
            var visited = new bool[Size * Size];
            var stack = new Stack<int>();
            var options = new List<int>(4);
            stack.Push(Entrance);
            visited[Entrance] = true;
            while (stack.Count > 0)
            {
                var c = stack.Peek();
                options.Clear();
                foreach (var n in Around(c))
                {
                    if (!visited[n]) options.Add(n);
                }

                if (options.Count == 0)
                {
                    stack.Pop();
                    continue;
                }

                var next = options[random.Next(options.Count)];
                SetOpen(c, next);
                visited[next] = true;
                stack.Push(next);
            }

            for (var c = 0; c < Size * Size; c++)
            {
                options.Clear();
                foreach (var n in Around(c))
                {
                    if (!IsOpen(c, n)) options.Add(n);
                }

                // 막다른 길 = 막힌 쪽 3개 (가장자리는 바깥이 없으니 Around에 안 들어감 → 열린 길 1개면 막다른 길)
                if (OpenCount(c) == 1 && options.Count > 0 && random.NextDouble() < LoopChance)
                {
                    SetOpen(c, options[random.Next(options.Count)]);
                }
            }
            OpenHall(LanternHall);
            OpenHall(BellHall);
        }

        private void OpenHall(int center)
        {
            for (var dz = -1; dz <= 1; dz++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var c = center + dx + dz * Size;
                if (dx < 1) SetOpen(c, c + 1);
                if (dz < 1) SetOpen(c, c + Size);
            }
        }

        public static int X(int cell) => cell % Size;
        public static int Z(int cell) => cell / Size;
        public static int Index(int x, int z) => x + z * Size;

        /// <summary>칸 중심 (방 좌표, 바닥)</summary>
        public static Vector3 LocalCenter(int cell) => new Vector3((X(cell) + 0.5f) * Cell, 0f, (Z(cell) + 0.5f) * Cell);

        /// <summary>칸 중심 (월드 좌표, 바닥)</summary>
        public static Vector3 Center(int cell) => LocalCenter(cell) + WorldLayout.MazeShift;

        /// <summary>월드 위치가 미로 칸 안이면 그 칸 (입구 홀·출구 방은 아님)</summary>
        public static bool TryCell(Vector3 world, out int cell)
        {
            var local = world - WorldLayout.MazeShift;
            var x = Mathf.FloorToInt(local.x / Cell);
            var z = Mathf.FloorToInt(local.z / Cell);
            cell = Index(x, z);
            return x >= 0 && x < Size && z >= 0 && z < Size && local.y > -2f && local.y < 4f;
        }

        /// <summary>출구 방 안 (출구 벽 틈을 지나 0.3 m 넘게 들어감)</summary>
        public static bool InExitRoom(Vector3 world)
        {
            var local = world - WorldLayout.MazeShift;
            return local.z > Extent + 0.3f && local.z < Extent + 12f && local.x > Extent - 14f && local.x < Extent + 6f && local.y > -2f && local.y < 4f;
        }

        public bool IsOpen(int a, int b)
        {
            if (b == a + 1 && Z(a) == Z(b)) return _east[a];
            if (b == a - 1 && Z(a) == Z(b)) return _east[b];
            if (b == a + Size) return _north[a];
            if (b == a - Size) return _north[b];
            return false;
        }

        /// <summary>격자 안 옆 칸들 (벽과 무관)</summary>
        public static IEnumerable<int> Around(int c)
        {
            int x = X(c), z = Z(c);
            if (x + 1 < Size) yield return c + 1;
            if (x > 0) yield return c - 1;
            if (z + 1 < Size) yield return c + Size;
            if (z > 0) yield return c - Size;
        }

        /// <summary>벽 없이 갈 수 있는 옆 칸들</summary>
        public IEnumerable<int> Neighbors(int c)
        {
            foreach (var n in Around(c))
            {
                if (IsOpen(c, n)) yield return n;
            }
        }

        /// <summary>from에서 각 칸까지 걸음 수 (못 가면 int.MaxValue). blocked 칸은 지나가지 않는다 (from은 예외).</summary>
        public void Distances(int from, int[] result, System.Func<int, bool> blocked = null)
        {
            for (var i = 0; i < result.Length; i++) result[i] = int.MaxValue;
            result[from] = 0;
            _queue.Clear();
            _queue.Enqueue(from);
            while (_queue.Count > 0)
            {
                var c = _queue.Dequeue();
                foreach (var n in Neighbors(c))
                {
                    if (result[n] != int.MaxValue || (blocked != null && blocked(n))) continue;
                    result[n] = result[c] + 1;
                    _queue.Enqueue(n);
                }
            }
        }

        /// <summary>
        /// 벽 상자들 (방 좌표: 중심, 크기). 한 줄로 이어진 벽은 상자 하나로 합친다. 입구·출구 틈은 비운다.
        /// </summary>
        public IEnumerable<(Vector3 center, Vector3 size)> WallBoxes()
        {
            // 가로벽: z 선 0..Size, 칸 x마다 벽인지
            for (var line = 0; line <= Size; line++)
            {
                var start = -1;
                for (var x = 0; x <= Size; x++)
                {
                    var wall = x < Size && HorizontalWall(x, line);
                    if (wall && start < 0) start = x;
                    if (!wall && start >= 0)
                    {
                        yield return Box(new Vector3(start * Cell, 0f, line * Cell), new Vector3(x * Cell, 0f, line * Cell));
                        start = -1;
                    }
                }
            }

            // 세로벽: x 선 0..Size, 칸 z마다 벽인지
            for (var line = 0; line <= Size; line++)
            {
                var start = -1;
                for (var z = 0; z <= Size; z++)
                {
                    var wall = z < Size && VerticalWall(line, z);
                    if (wall && start < 0) start = z;
                    if (!wall && start >= 0)
                    {
                        yield return Box(new Vector3(line * Cell, 0f, start * Cell), new Vector3(line * Cell, 0f, z * Cell));
                        start = -1;
                    }
                }
            }
        }

        // z = line 선 위, 칸 x 구간의 벽 (line 0 = 남쪽 바깥, Size = 북쪽 바깥)
        private bool HorizontalWall(int x, int line)
        {
            if (line == 0) return x != X(Entrance);
            if (line == Size) return x != X(Exit);
            return !_north[Index(x, line - 1)];
        }

        private bool VerticalWall(int line, int z)
        {
            if (line == 0 || line == Size) return true;
            return !_east[Index(line - 1, z)];
        }

        // 두 끝점 사이 벽 (모서리가 비지 않게 두께만큼 늘림)
        private static (Vector3, Vector3) Box(Vector3 a, Vector3 b)
        {
            var center = (a + b) / 2f + Vector3.up * (WallHeight / 2f);
            var length = Vector3.Distance(a, b) + WallThickness;
            var size = Mathf.Approximately(a.z, b.z)
                ? new Vector3(length, WallHeight, WallThickness)
                : new Vector3(WallThickness, WallHeight, length);
            return (center, size);
        }

        private void SetOpen(int a, int b)
        {
            if (b == a + 1) _east[a] = true;
            else if (b == a - 1) _east[b] = true;
            else if (b == a + Size) _north[a] = true;
            else if (b == a - Size) _north[b] = true;
        }

        private int OpenCount(int c)
        {
            var count = 0;
            foreach (var _ in Neighbors(c)) count++;
            return count;
        }
    }
}
