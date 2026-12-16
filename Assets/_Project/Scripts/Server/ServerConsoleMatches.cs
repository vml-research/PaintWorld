using System.Collections.Generic;
using System.Linq;
using JobExperienceWorld.Maze;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Race;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace JobExperienceWorld.Server
{
    public partial class ServerConsole
    {
        private readonly List<(VisualElement row, Label percent, Label players)> _scores = new();
        private bool _resetting;

        private void BindMatches()
        {
            _scores.Clear();
            var scores = _root.Q("scores");
            AddLabel(scores, "wrap").name = "no-scores";
            for (var i = 0; i < PaintPalette.Count; i++)
            {
                var row = new VisualElement();
                scores.Add(row);
                row.AddToClassList("line");
                row.AddToClassList("space");
                var dot = AddLabel(row, "swatch");
                dot.text = "●";
                dot.style.color = PaintPalette.Colors[i];
                AddLabel(row, "zone").text = PaintPalette.Names[i];
                var percent = AddLabel(row, "ping");
                var players = AddLabel(row, "wrap");
                players.AddToClassList("fill");
                _scores.Add((row, percent, players));
            }

            Btn("switch-mode").clicked += () =>
            {
                var match = ArenaMatch.Instance;
                if (match == null || !match.IsSpawned) return;
                if (match.RoundMode && match.CurrentPhase == ArenaMatch.Phase.Playing)
                    Confirm("자유 모드로 전환할까요?", "진행 중인 라운드를 중단합니다.", "전환하기",
                        () => match.ServerSetRoundMode(false));
                else match.ServerSetRoundMode(!match.RoundMode);
                _nextRows = 0;
            };
            Btn("end").clicked += () => Confirm("라운드를 끝낼까요?", "지금까지의 점수로 결과를 집계합니다.",
                "지금 끝내기", () => ArenaMatch.Instance?.ServerEndNow());
            Btn("clear-paint").clicked += () => Confirm("물감 초기화", "경기장에 칠한 물감과 점수를 모두 지울까요?",
                "초기화하기", () => TurfManager.Instance?.ServerReset());
            Btn("reset-maze").clicked += () => ResetRecords(ZoneKind.Maze);
            Btn("ghosts").clicked += () =>
            {
                var director = MazeDirector.Instance;
                if (director == null) return;
                director.Enabled = !director.Enabled;
                Debug.Log($"[ServerConsole] 미로 귀신 {(director.Enabled ? "켬" : "끔")}");
                _nextRows = 0;
            };
            Btn("slow").clicked += () =>
            {
                var director = MazeDirector.Instance;
                if (director == null) return;
                director.Slow = !director.Slow;
                Debug.Log($"[ServerConsole] 미로 귀신 {(director.Slow ? "느리게" : "보통")}");
                _nextRows = 0;
            };
            Btn("maze-new").clicked += () => Confirm("미로 지도를 새로 만들까요?",
                "지금 판이 끝나고 병이 사라집니다. 미로 안에 있는 사람은 벽 안에 갇힐 수 있으니 미로가 빌 때만 누르세요.", "새 지도",
                () => MazeRun.Instance?.ServerNewMap());
            Btn("coins").clicked += () => Confirm("모든 PC의 적립 코인을 지울까요?",
                "오전·오후 조를 교체할 때만 초기화하세요. 기본 코인은 유지됩니다.", "코인 초기화", ResetCoins);
        }

        private void ResetCoins()
        {
            if (_resetting || PointsReporter.Instance == null) return;
            _resetting = true;
            Text("coin-info").text = "코인을 초기화하고 있습니다.";
            PointsReporter.Instance.ResetAll(ok =>
            {
                if (this == null) return;
                _resetting = false;
                var info = Text("coin-info");
                info.text = ok ? "모든 PC의 적립 코인을 초기화했습니다." : "초기화 실패. 캐릭터 서버 연결을 확인하세요.";
                info.EnableInClassList("danger", !ok);
                if (ok) Debug.Log("[ServerConsole] 장식 포인트 초기화");
                else Debug.LogWarning("[ServerConsole] 장식 포인트 초기화 실패 (캐릭터 서버 확인)");
            });
        }

        private void ResetRecords(ZoneKind kind)
        {
            var title = "공포 미로";
            Confirm($"{title} 기록 초기화", $"{title}의 모든 기록을 지울까요?", "기록 초기화",
                () => RaceRecords.For(kind)?.ServerReset());
        }

        private void RefreshMatches()
        {
            var match = ArenaMatch.Instance;
            var active = match != null && match.IsSpawned;
            var round = active && match.RoundMode;
            var status = ArenaMatch.StatusText(out var urgent);
            Text("round").text = !active ? "경기장 없음" : !round ? "자유 모드 · 시간 제한 없음"
                : $"라운드 모드 · {(status.Length > 0 ? status : "참가자 대기 중")}";
            Text("round").EnableInClassList("pending", urgent);
            Btn("switch-mode").text = round ? "자유 모드로" : "라운드 모드로";
            Btn("switch-mode").SetEnabled(active);
            Btn("end").SetEnabled(active && match.CurrentPhase == ArenaMatch.Phase.Playing);
            Btn("coins").SetEnabled(!_resetting && PointsReporter.Instance != null);
            RefreshScores();
            RefreshRecords("maze", ZoneKind.Maze);
            var director = MazeDirector.Instance;
            Btn("ghosts").SetEnabled(director != null);
            Btn("slow").SetEnabled(director != null);
            if (director == null)
            {
                Text("ghost-state").text = "미로 방 없음";
                return;
            }
            var ghosts = MazeGhost.All.Count(g => g.Active);
            var run = MazeRun.Instance;
            var runText = run == null || !run.IsSpawned ? "" : !run.Running ? $"    ·    대기 (지도 {run.Seed})"
                : run.DoorOpen ? "    ·    문 열림" : $"    ·    병 {run.Poured}/{run.Needed}";
            Text("ghost-state").text = $"미로 안 {director.PlayersInMaze}명    ·    귀신 {ghosts}마리    ·    {(director.Enabled ? "켜짐" : "꺼짐")}    ·    {(director.Slow ? "느리게" : "보통")}{runText}";
            Btn("ghosts").text = director.Enabled ? "귀신 끄기" : "귀신 켜기";
            Btn("slow").text = director.Slow ? "보통 속도로" : "느리게";
        }

        private void RefreshScores()
        {
            var turf = TurfManager.Instance;
            var active = turf != null && turf.IsSpawned;
            Btn("clear-paint").SetEnabled(active);
            var any = false;
            for (var i = 0; i < _scores.Count; i++)
            {
                var score = _scores[i];
                var percent = active ? turf.Percent(i) : 0f;
                var names = _rows.Where(r => r.Paint != null && r.Paint.ColorIndex == i)
                    .Select(r => $"{(r.Player != null ? r.Player.DisplayName : r.ClientId.ToString())} ({r.Paint.Downs})");
                var users = string.Join(", ", names);
                var show = active && (percent > 0 || users.Length > 0);
                Show(score.row, show);
                if (!show) continue;
                any = true;
                score.percent.text = $"{percent:0.0}%";
                score.players.text = users;
            }
            Show(Text("no-scores"), !any);
            Text("no-scores").text = active ? "아직 칠한 사람이 없습니다." : "경기장 없음";
        }

        private void RefreshRecords(string key, ZoneKind kind)
        {
            var records = RaceRecords.For(kind);
            var active = records != null && records.IsSpawned;
            var top = active ? string.Join("\n", records.Top.Take(3).Select((r, i) =>
                $"{i + 1}위    {r.Name}      {RaceRecords.Format(r.Seconds)}")) : "";
            Text(key).text = !active ? "기록판 없음" : top.Length == 0 ? "아직 완주한 사람이 없습니다." : top;
            Btn("reset-" + key).SetEnabled(active && top.Length > 0);
        }
    }
}
