using System.Collections.Generic;
using JobExperienceWorld.World;
using UnityEngine;

namespace JobExperienceWorld.Maze
{
    /// <summary>
    /// 공포 미로 칸 구조 (지시서 025, 054a: 시드마다 다른 지도). 같은 시드면 모든 기기가 같은 벽·방·병 자리를 만든다.
    /// 칸 번호 = x + z × Size. 방 좌표(원점 = 미로 남서 모서리)로 짓고 WorldLayout.MazeShift만큼 옮긴다.
    /// 입구 = 칸 (0, 0)의 남쪽, 출구 = 칸 (Size−1, Size−1)의 북쪽 (고정, 안쪽만 바뀐다).
    /// 방: 휴게실 3개(3×3, 귀신이 안 들어감, 잡히면 돌아옴), 사무실 10개(2×2, 물감 병이 놓임). 나머지는 복도.
    /// </summary>
    public sealed class MazeGrid
    {
        public const int Size = 17;
        public const float Cell = 4.2f;
        public const float WallHeight = 3.4f;
        public const float WallThickness = 0.3f;
        public const float Extent = Size * Cell;
        public const int Entrance = 0;
        public const int Exit = Size * Size - 1;
        public const int OfficeCount = 10, MinOffices = 8, RefugeCount = 3;
        public const int JarSpotCount = MazeRunRules.MaxJars + MazeRunRules.ExtraJars;
        private const double LoopChance = 0.35; // 막다른 길을 뚫어 고리를 만드는 비율 (귀신을 돌아서 피할 수 있게)

        /// <summary>지금 쓰는 지도. MazeMap이 시드를 받아 바꾼다 (null이면 시드 0 지도).</summary>
        public static MazeGrid Current
        {
            get => _current ??= new MazeGrid(0);
            set => _current = value;
        }

        private static MazeGrid _current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _current = null;

        public readonly int Seed;
        /// <summary>휴게실 중심 칸 (남쪽부터)</summary>
        public readonly int[] Refuges = new int[RefugeCount];
        /// <summary>사무실 남서 칸 (2×2)</summary>
        public readonly List<int> Offices = new List<int>(OfficeCount);
        /// <summary>물감 병 자리 (칸, 겹치지 않음, 입구에서 먼 곳)</summary>
        public readonly List<int> JarSpots = new List<int>(JarSpotCount);

        // Start와 End는 양쪽 대기 칸, 실제로 막히는 곳은 그 사이 한 칸이다.
        public readonly struct Trap
        {
            public readonly int Start, End, Kind, Direction;
            public int Middle => Start + Direction;
            public Trap(int middle, int direction, int kind)
            {
                Start = middle - direction;
                End = middle + direction;
                Direction = direction;
                Kind = kind;
            }
        }

        public readonly List<Trap> Traps = new List<Trap>(6);
        private readonly bool[] _trap = new bool[Size * Size];
        public bool IsTrap(int c) => _trap[c];

        // _east[c]: 칸 c와 동쪽 칸 사이가 뚫림, _north[c]: 북쪽 칸 사이가 뚫림
        private readonly bool[] _east = new bool[Size * Size];
        private readonly bool[] _north = new bool[Size * Size];
        private readonly int[] _room = new int[Size * Size]; // 0 복도, 1 사무실, 2 휴게실
        private readonly Queue<int> _queue = new Queue<int>();

        public MazeGrid(int seed)
        {
            Seed = seed;
            var random = new System.Random(seed);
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

                if (OpenCount(c) == 1 && options.Count > 0 && random.NextDouble() < LoopChance)
                {
                    SetOpen(c, options[random.Next(options.Count)]);
                }
            }

            // 남쪽부터 세 띠에서 고르되 3×3 영역이 겹치면 x를 한 칸씩 옮긴다.
            for (var i = 0; i < Refuges.Length; i++)
            {
                var x = 2 + random.Next(Size - 4);
                var z = 3 + 4 * i + random.Next(3);
                while (i > 0 && z - Z(Refuges[i - 1]) < 3 && Mathf.Abs(x - X(Refuges[i - 1])) < 3)
                    x = x == Size - 3 ? 2 : x + 1;
                Refuges[i] = Index(x, z);
            }
            foreach (var refuge in Refuges) OpenBlock(refuge - 1 - Size, 3, 2);

            // 사무실: 2×2, 휴게실·다른 사무실과 한 칸 띄우고 입구·출구 칸은 피한다.
            var candidates = new List<int>();
            for (var c = 0; c < Size * Size; c++) candidates.Add(c);
            for (var i = candidates.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            foreach (var candidate in candidates)
            {
                if (Offices.Count >= OfficeCount) break;
                int x = X(candidate), z = Z(candidate);
                if (!BlockFree(x, z, 2)) continue;
                var origin = Index(x, z);
                Offices.Add(origin);
                OpenBlock(origin, 2, 1);
            }

            // 병 자리: 사무실마다 한 칸(입구에서 가장 먼 칸) → 모자라면 입구에서 먼 막다른 길
            var distance = new int[Size * Size];
            Distances(Entrance, distance);
            var clear = PlaceTraps(candidates, distance, random.Next(3));
            foreach (var c in candidates)
            {
                if (JarSpots.Count == MazeRunRules.ExtraJars) break;
                if (clear[c] == int.MaxValue && _room[c] == 0 && !InSegment(c) && OpenCount(c) == 1 && distance[c] >= 6)
                    JarSpots.Add(c);
            }
            // 앞의 보너스만 예외. 나머지는 모두 안전 경로에서 골라 어떤 배치 수에서도 필요량을 보장한다.
            var reserved = JarSpots.Count;
            foreach (var office in Offices)
            {
                if (JarSpots.Count == JarSpotCount) break;
                if (clear[office] == int.MaxValue) continue;
                var best = office;
                foreach (var c in BlockCells(office, 2))
                {
                    if (distance[c] > distance[best]) best = c;
                }

                JarSpots.Add(best);
            }

            var deadEnds = new List<int>();
            for (var c = 0; c < Size * Size; c++)
            {
                if (clear[c] != int.MaxValue && _room[c] == 0 && c != Exit && OpenCount(c) == 1 && distance[c] >= 6) deadEnds.Add(c);
            }

            while (JarSpots.Count < JarSpotCount && deadEnds.Count > 0)
            {
                var i = random.Next(deadEnds.Count);
                JarSpots.Add(deadEnds[i]);
                deadEnds.RemoveAt(i);
            }

            // 그래도 모자라면 입구에서 먼 복도 칸
            for (var c = Size * Size - 2; JarSpots.Count < JarSpotCount && c > 0; c--)
            {
                if (clear[c] != int.MaxValue && _room[c] == 0 && distance[c] >= 6 && !JarSpots.Contains(c)) JarSpots.Add(c);
            }

            // 사무실 순서도 섞어 병 색이 판마다 다른 곳에 놓이게
            for (var i = JarSpots.Count - 1; i > reserved; i--)
            {
                var j = random.Next(reserved, i + 1);
                (JarSpots[i], JarSpots[j]) = (JarSpots[j], JarSpots[i]);
            }
        }

        private static int Separation(int a, int b) => Mathf.Abs(X(a) - X(b)) + Mathf.Abs(Z(a) - Z(b));

        private bool InSegment(int c)
        {
            foreach (var t in Traps)
                if (c == t.Start || c == t.Middle || c == t.End) return true;
            return false;
        }

        private bool NearSegment(int c)
        {
            foreach (var t in Traps)
                if (Separation(c, t.Start) < 2 || Separation(c, t.Middle) < 2 || Separation(c, t.End) < 2) return true;
            return false;
        }

        private int[] PlaceTraps(List<int> shuffled, int[] fromEntrance, int kind)
        {
            var fromExit = new int[Size * Size];
            var path = new int[Size * Size];
            Distances(Exit, fromExit);
            bool Allowed(int c) => _room[c] == 0 && fromEntrance[c] > 2 && fromExit[c] > 2;
            bool GhostBlocked(int c) => IsTrap(c) || IsRefuge(c) || fromEntrance[c] <= 1;
            var patrolArea = new int[Size * Size];
            int Reach()
            {
                Distances(Exit, patrolArea, GhostBlocked);
                var count = 0;
                foreach (var d in patrolArea) if (d != int.MaxValue) count++;
                return count;
            }
            var minimum = Reach() * 0.8f;
            var priority = new List<int>();
            var ordinary = new List<int>();
            var ends = new List<int>();
            foreach (var c in shuffled)
                if (_room[c] == 0 && fromEntrance[c] >= 6 && OpenCount(c) == 1) ends.Add(c);

            int Axis(int c) => _east[c] ? 1 : Size;
            foreach (var c in shuffled)
            {
                if (!Allowed(c) || OpenCount(c) != 2) continue;
                var step = Axis(c);
                if (c < step || c + step > Exit || !IsOpen(c, c - step) || !IsOpen(c, c + step) || !Allowed(c - step) || !Allowed(c + step)) continue;
                _trap[c] = true;
                Distances(Entrance, path, IsTrap);
                _trap[c] = false;
                if (path[Exit] == int.MaxValue) continue;
                var bonus = false;
                foreach (var end in ends)
                    if (path[end] == int.MaxValue && end != c - step && end != c + step) { bonus = true; break; }
                (bonus ? priority : ordinary).Add(c);
            }

            priority.AddRange(ordinary);
            foreach (var c in priority)
            {
                if (Traps.Count == 6) break;
                var step = Axis(c);
                if (NearSegment(c) || NearSegment(c - step) || NearSegment(c + step)) continue;
                _trap[c] = true;
                Distances(Entrance, path, IsTrap);
                if (path[Exit] == int.MaxValue || Reach() < minimum)
                {
                    _trap[c] = false;
                    continue;
                }
                Traps.Add(new Trap(c, step, (kind + Traps.Count) % 3));
            }
            Distances(Entrance, path, IsTrap);
            return path;
        }

        // x, z를 남서로 하는 n×n 칸이 격자 안이고, 둘레 1칸까지 다른 방이 없고, 입구·출구에 닿지 않는다
        private bool BlockFree(int x, int z, int n)
        {
            if (x < 0 || z < 0 || x + n > Size || z + n > Size || x + z < 4) return false; // 입구 가까이에는 사무실(병 자리) 없음
            for (var dz = -1; dz <= n; dz++)
            for (var dx = -1; dx <= n; dx++)
            {
                int cx = x + dx, cz = z + dz;
                if (cx < 0 || cz < 0 || cx >= Size || cz >= Size) continue;
                var c = Index(cx, cz);
                if (_room[c] != 0) return false;
                if (dx >= 0 && dx < n && dz >= 0 && dz < n && (c == Entrance || c == Exit || c == Entrance + 1 || c == Entrance + Size || c == Exit - 1 || c == Exit - Size)) return false;
            }

            return true;
        }

        private void OpenBlock(int origin, int n, int kind)
        {
            foreach (var c in BlockCells(origin, n))
            {
                _room[c] = kind;
                int x = X(c) - X(origin), z = Z(c) - Z(origin);
                if (x < n - 1) SetOpen(c, c + 1);
                if (z < n - 1) SetOpen(c, c + Size);
            }
        }

        private static IEnumerable<int> BlockCells(int origin, int n)
        {
            for (var dz = 0; dz < n; dz++)
            for (var dx = 0; dx < n; dx++)
                yield return origin + dx + dz * Size;
        }

        public static int X(int cell) => cell % Size;
        public static int Z(int cell) => cell / Size;
        public static int Index(int x, int z) => x + z * Size;

        /// <summary>칸이 휴게실(3×3) 안이면 그 휴게실 번호 0~2, 아니면 −1</summary>
        public int RefugeOf(int cell)
        {
            for (var i = 0; i < Refuges.Length; i++)
            {
                if (Mathf.Abs(X(cell) - X(Refuges[i])) <= 1 && Mathf.Abs(Z(cell) - Z(Refuges[i])) <= 1) return i;
            }

            return -1;
        }

        /// <summary>휴게실 중심 칸 (안전한 칸: 귀신이 안 들어감, 밟으면 저장)</summary>
        public bool IsRefugeCenter(int cell) => System.Array.IndexOf(Refuges, cell) >= 0;

        public bool IsOffice(int cell) => _room[cell] == 1;
        public bool IsRefuge(int cell) => _room[cell] == 2;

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

        /// <summary>입구 홀 안 (미로 남쪽, 방 좌표 x −6~9, z −10~0)</summary>
        public static bool InEntranceHall(Vector3 world)
        {
            var local = world - WorldLayout.MazeShift;
            return local.z < 0f && local.z > -10.5f && local.x > -6.5f && local.x < 9.5f && local.y > -2f && local.y < 4f;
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

        public int OpenCount(int c)
        {
            var count = 0;
            foreach (var _ in Neighbors(c)) count++;
            return count;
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
                // 반복 BFS에서 칸마다 IEnumerable을 만들지 않는다.
                if (_east[c]) Visit(c, c + 1);
                if (X(c) > 0 && _east[c - 1]) Visit(c, c - 1);
                if (_north[c]) Visit(c, c + Size);
                if (c >= Size && _north[c - Size]) Visit(c, c - Size);
            }

            void Visit(int c, int n)
            {
                if (result[n] != int.MaxValue || (blocked != null && blocked(n))) return;
                result[n] = result[c] + 1;
                _queue.Enqueue(n);
            }
        }

        /// <summary>벽 배치 해시 (같은 시드 → 같은 값, EditMode 테스트용)</summary>
        public int WallHash()
        {
            unchecked
            {
                var hash = 17;
                for (var c = 0; c < Size * Size; c++)
                {
                    hash = hash * 31 + (_east[c] ? 1 : 0) + (_north[c] ? 2 : 0) + _room[c] * 4;
                }

                foreach (var spot in JarSpots) hash = hash * 31 + spot;
                return hash;
            }
        }

        /// <summary>
        /// 벽 상자들 (방 좌표: 중심, 크기). 한 줄로 이어진 벽은 상자 하나로 합친다. 입구·출구 틈은 비운다.
        /// </summary>
        public IEnumerable<(Vector3 center, Vector3 size)> WallBoxes()
        {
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
        public bool HorizontalWall(int x, int line)
        {
            if (line == 0) return x != X(Entrance);
            if (line == Size) return x != X(Exit);
            return !_north[Index(x, line - 1)];
        }

        public bool VerticalWall(int line, int z)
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
    }
}
