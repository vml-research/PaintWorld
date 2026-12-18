using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace JobExperienceWorld.Server
{
    /// <summary>
    /// [Quest 모두 실행]: USB로 꽂힌 Quest는 무선 ADB를 켜고, 같은 Wi-Fi(/24)에서 무선 ADB가 켜진 Quest를 찾아
    /// 모두 VR 앱을 켠다 (adb monkey). Quest를 재부팅하면 무선 ADB가 꺼져 USB로 한 번 다시 꽂아야 한다.
    /// adb는 서버 빌드의 adb 폴더(BuildScript가 Unity SDK에서 복사) → 없으면 PATH.
    /// </summary>
    public partial class ServerConsole
    {
        private const string QuestPackage = "com.jobexperience.world";
        private const int WirelessPort = 5555;

        private Label _questInfo;
        private string _adb;
        private volatile bool _questRunning;
        private volatile string _questText = "USB로 연결된 Quest에서 앱을 켭니다.";

        private void BindQuest()
        {
            _questInfo = Text("quest-info");
            var bundled = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)) ?? "", "adb", "adb.exe");
            _adb = File.Exists(bundled) ? bundled : "adb";
            Btn("quest-launch").clicked += () =>
            {
                if (_questRunning) return;
                _questRunning = true;
                _questText = "실행 중…";
                Task.Run(LaunchQuests);
            };
        }

        private void TickQuest()
        {
            if (_questInfo.text != _questText) _questInfo.text = _questText;
            Btn("quest-launch").SetEnabled(!_questRunning);
        }

        private void LaunchQuests()
        {
            try
            {
                var adb = _adb;

                // 1) USB로 꽂힌 Quest는 무선 ADB(5555)를 켠다. Quest를 재부팅하면 꺼지므로 그날 한 번 꽂아 주면 된다.
                var enabled = 0;
                foreach (var (serial, state) in ReadDevices(adb))
                {
                    if (state != "device" || serial.Contains(":")) continue;
                    if (RunAdb(adb, $"-s {serial} shell getprop service.adb.tcp.port").Trim() == WirelessPort.ToString()) continue;
                    RunAdb(adb, $"-s {serial} tcpip {WirelessPort}");
                    enabled++;
                }
                if (enabled > 0) Thread.Sleep(3000); // adbd가 무선 모드로 다시 뜨는 시간

                // 2) 이 PC와 같은 망(/24)에서 5555가 열린 기기를 찾아 연결한다 (DHCP로 IP가 바뀌어도 찾음).
                _questText = "같은 Wi-Fi의 Quest 찾는 중…";
                foreach (var ip in FindWirelessDevices())
                {
                    RunAdb(adb, $"connect {ip}:{WirelessPort}");
                }
                Thread.Sleep(1000);

                // 3) 같은 기기가 USB·Wi-Fi 둘 다 보이면 한 번만 실행한다 (ro.serialno로 묶음).
                _questText = "실행 중…";
                var ok = 0;
                var unauthorized = 0;
                var failed = new List<string>();
                var launched = new HashSet<string>();
                foreach (var (serial, state) in ReadDevices(adb).OrderBy(d => d.serial.Contains(":")))
                {
                    if (state == "unauthorized") { unauthorized++; continue; }
                    if (state != "device") { failed.Add($"{serial}({state})"); continue; }
                    var id = RunAdb(adb, $"-s {serial} shell getprop ro.serialno").Trim();
                    if (id.Length > 0 && !launched.Add(id)) continue;
                    var output = RunAdb(adb, $"-s {serial} shell monkey -p {QuestPackage} -c android.intent.category.LAUNCHER 1");
                    if (output.Contains("Events injected: 1")) ok++;
                    else failed.Add(output.Contains("No activities found") ? $"{serial}(앱 없음)" : serial);
                }

                // 다음 서버 업데이트 때 adb.exe가 잠겨 덮어쓰기에 실패하지 않게 adb 서버를 끈다.
                // Quest 쪽 무선 모드는 그대로라 다음에 누르면 다시 찾아 연결한다.
                RunAdb(adb, "kill-server");

                var text = ok + unauthorized + failed.Count == 0
                    ? "Quest를 찾지 못했습니다. 재부팅한 Quest는 USB로 한 번 꽂고 누르세요 (무선 ADB가 꺼짐)."
                    : $"{DateTime.Now:HH:mm:ss} 실행 {ok}대" + (enabled > 0 ? $" · 무선 켬 {enabled}대 (이제 USB를 빼도 됨)" : "");
                if (unauthorized > 0) text += $"\n승인 필요 {unauthorized}대: 헤드셋 안에서 'USB 디버깅 허용'(항상 허용)을 누르고 다시 누르세요.";
                if (failed.Count > 0) text += $"\n실패: {string.Join(", ", failed)}";
                _questText = text;
            }
            catch (Exception e)
            {
                _questText = $"adb 실행 실패: {e.Message}";
            }
            finally
            {
                _questRunning = false;
            }
        }

        private static List<(string serial, string state)> ReadDevices(string adb)
        {
            var result = new List<(string, string)>();
            foreach (var line in RunAdb(adb, "devices").Split('\n'))
            {
                var parts = line.Trim().Split('\t');
                if (parts.Length == 2) result.Add((parts[0], parts[1]));
            }
            return result;
        }

        // 사설망 IPv4(/24)만 훑는다. Tailscale(100.x) 등은 건너뜀.
        private static List<string> FindWirelessDevices()
        {
            var own = GetLanIps().ToList();
            var targets = new HashSet<string>();
            foreach (var ownIp in own)
            {
                var b = ownIp.Split('.').Select(int.Parse).ToArray();
                var isPrivate = b[0] == 10 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31);
                if (!isPrivate) continue;
                for (var i = 1; i < 255; i++)
                {
                    var ip = $"{b[0]}.{b[1]}.{b[2]}.{i}";
                    if (!own.Contains(ip)) targets.Add(ip);
                }
            }

            var list = targets.ToList();
            var found = Task.WhenAll(list.Select(IsPortOpen)).Result;
            return list.Where((ip, i) => found[i]).ToList();
        }

        private static async Task<bool> IsPortOpen(string ip)
        {
            using (var client = new TcpClient())
            {
                var connect = client.ConnectAsync(ip, WirelessPort);
                // 시간 초과·거절 예외가 관찰되지 않은 채 남지 않게 한다.
                _ = connect.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                return await Task.WhenAny(connect, Task.Delay(800)) == connect && connect.Status == TaskStatus.RanToCompletion;
            }
        }

        private static string RunAdb(string adb, string args)
        {
            using (var p = Process.Start(new ProcessStartInfo(adb, args)
                   {
                       UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                   }))
            {
                if (p == null) return "";
                var error = p.StandardError.ReadToEndAsync();
                var output = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(15000)) p.Kill();
                return output.Result + error.Result;
            }
        }
    }
}
