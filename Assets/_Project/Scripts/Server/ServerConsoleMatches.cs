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
            Btn("reset-race").clicked += () => ResetRecords(ZoneKind.Race);
            Btn("party-mode").clicked += () =>
            {
                var party = RaceParty.Instance;
                if (party == null || !party.IsSpawned) return;
                if (party.PartyOn && party.CurrentPhase == RacePartyRules.Phase.Running)
                    Confirm("레이스 파티를 끌까요?", "달리는 중인 라운드를 중단하고 각자 기록 도전으로 돌아갑니다.", "끄기",
                        () => party.ServerSetPartyOn(false));
                else party.ServerSetPartyOn(!party.PartyOn);
                _nextRows = 0;
            };
            Btn("party-start").clicked += () => RaceParty.Instance?.ServerStartNow();
            Btn("party-end").clicked += () => Confirm("레이스 라운드를 끝낼까요?", "지금까지 골인한 순서로 결과를 냅니다.",
                "라운드 끝내기", () => RaceParty.Instance?.ServerEndNow());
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
            var title = kind == ZoneKind.Race ? "장애물 레이스" : "공포 미로";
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
            RefreshParty();
            RefreshRecords("race", ZoneKind.Race);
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

        // 지시서 052a·052b: 레이스 파티 (레이스 → 버티기 → 결승) 상태·참가자
        private string NameOf(ulong clientId)
        {
            var player = _rows.Where(r => r.ClientId == clientId).Select(r => r.Player).FirstOrDefault();
            return player != null ? player.DisplayName : $"#{clientId}";
        }

        private void RefreshParty()
        {
            var party = RaceParty.Instance;
            var active = party != null && party.IsSpawned;
            var on = active && party.PartyOn;
            var phase = active ? party.CurrentPhase : RacePartyRules.Phase.Idle;
            var seconds = active ? Mathf.CeilToInt(party.Remaining) : 0;
            var n = active ? party.Participants : 0;
            var round = active ? party.CurrentRound : RacePartyRules.Round.Race;
            var label = RacePartyRules.Label(round);
            var champion = active && party.Champion.HasValue ? NameOf(party.Champion.Value) : null;
            Text("party-state").text = !active ? "레이스 방 없음" : !on ? "파티 꺼짐 · 각자 기록 도전" : phase switch
            {
                RacePartyRules.Phase.Gathering => champion != null ? $"모이는 중 · {seconds}초 뒤 시작 · 지난 우승 {champion}" : $"모이는 중 · {seconds}초 뒤 시작",
                RacePartyRules.Phase.Countdown => $"{label} 카운트다운 {seconds}",
                RacePartyRules.Phase.Running => round == RacePartyRules.Round.Final
                    ? $"결승 · {n}명 · {seconds}초"
                    : $"{label} · {n}명 · 통과 {RacePartyRules.QualifyCount(n)}명 · {seconds}초",
                RacePartyRules.Phase.Results => champion != null && round == RacePartyRules.Round.Final ? $"결승 결과 · 우승 {champion} · {seconds}초" : $"{label} 결과 · {seconds}초",
                _ => "레이스 방에 사람 없음",
            };
            Btn("party-mode").text = on ? "파티 끄기" : "파티 켜기";
            Btn("party-mode").SetEnabled(active);
            Btn("party-start").SetEnabled(on && phase != RacePartyRules.Phase.Countdown && phase != RacePartyRules.Phase.Running);
            Btn("party-start").text = phase == RacePartyRules.Phase.Results && round != RacePartyRules.Round.Final ? "다음 라운드" : "지금 시작";
            Btn("party-end").SetEnabled(on && phase == RacePartyRules.Phase.Running);

            var lines = new List<string>();
            if (on)
            {
                var survive = round == RacePartyRules.Round.Survive;
                foreach (var entry in party.Entries.OrderBy(e => e.Rank == 0 ? int.MaxValue : e.Rank))
                {
                    var name = NameOf(entry.ClientId);
                    var state = (RacePartyRules.EntryState)entry.State switch
                    {
                        RacePartyRules.EntryState.Finished => survive ? $"{entry.Rank}등  끝까지 버팀" : $"{entry.Rank}등  {RaceRecords.Format(entry.Seconds)}",
                        RacePartyRules.EntryState.Fell => entry.Rank > 0 ? $"{entry.Rank}등  떨어짐 {RaceRecords.Format(entry.Seconds)}" : $"떨어짐 {RaceRecords.Format(entry.Seconds)}",
                        RacePartyRules.EntryState.Left => "나감",
                        _ => survive ? "버티는 중" : "달리는 중",
                    };
                    var pass = phase == RacePartyRules.Phase.Results && round != RacePartyRules.Round.Final
                        ? RacePartyRules.IsQualified(entry.State, entry.Rank, n) ? "  · 통과" : "  · 유령" : "";
                    lines.Add($"{name}    {state}{pass}");
                }
            }
            Text("party-entries").text = string.Join("\n", lines);
            Show(Text("party-entries"), lines.Count > 0);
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
