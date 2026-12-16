using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;

namespace JobExperienceWorld.Server
{
    /// <summary>
    /// 지시서 058: 개발 PC가 Taildrop으로 보낸 서버 업데이트 zip을 찾아 [업데이트 적용]으로 설치한다.
    /// 자동 적용은 하지 않는다 (적용하는 동안 모든 접속이 끊긴다).
    /// </summary>
    public partial class ServerConsole
    {
        private const float UpdateCheckSeconds = 30f;
        private const string UpdatePattern = "PaintWorldServer_update_*.zip";
        private const string InfoEntry = "PaintWorldServer/update-info.json";

        [Serializable]
        private class UpdateInfo
        {
            public string createdAt;
            public string paintWorld;
            public string paninting;
        }

        private string _updateRoot;      // PaintWorldServer 폴더 (GameServer의 상위), 없으면 기능 끔
        private float _nextUpdateCheck;
        private volatile bool _updateChecking;
        private bool _updateStarting;
        private volatile string _updateZip, _updateText = "확인 중…";

        private void BindUpdate()
        {
            if (Application.isEditor)
            {
                Show(_root.Q("update-card"), false);
                return;
            }

            if (_updateRoot == null)
            {
                var game = Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)); // GameServer
                var root = Path.GetDirectoryName(game);
                var script = Path.Combine(game, "server_update.ps1");
                if (root != null && Directory.Exists(Path.Combine(root, "3D_Paninting")) && File.Exists(script))
                {
                    _updateRoot = root;
                }
                else
                {
                    _updateText = "이 폴더 구조에서는 쓸 수 없습니다 (PaintWorldServer\\GameServer\\server_update.ps1 필요).";
                }
            }

            Btn("update").clicked += () =>
            {
                var zip = _updateZip;
                if (zip == null) return;
                Confirm("서버를 업데이트할까요?",
                    $"{Path.GetFileName(zip)}\n관제 앱과 캐릭터 서버를 끄고 덮어쓴 뒤 다시 켭니다(1~3분). " +
                    "접속한 Quest·학생 PC는 모두 끊깁니다. 학생 데이터(data)는 그대로 둡니다.",
                    "업데이트", () => StartUpdate(zip));
            };
        }

        private void TickUpdate()
        {
            if (_updateRoot == null || _updateChecking || Time.unscaledTime < _nextUpdateCheck) return;
            _nextUpdateCheck = Time.unscaledTime + UpdateCheckSeconds;
            _updateChecking = true;
            var root = _updateRoot;
            Task.Run(() =>
            {
                try { FindUpdate(root); }
                catch (Exception e) { _updateText = "업데이트 확인 실패: " + e.Message; }
                finally { _updateChecking = false; }
            });
        }

        private void RefreshUpdate()
        {
            if (Application.isEditor) return;
            Text("update-info").text = _updateText;
            Btn("update").SetEnabled(_updateZip != null && !_updateStarting);
        }

        /// <summary>받은 파일 폴더의 업데이트 중 설치본보다 새로운 가장 최신 것. (스레드에서 실행)</summary>
        private void FindUpdate(string root)
        {
            var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            Directory.CreateDirectory(downloads);
            TailscaleGet(downloads);
            var installed = ReadInfo(Path.Combine(root, "update-info.json"));
            string best = null;
            UpdateInfo bestInfo = null;
            foreach (var zip in Directory.GetFiles(downloads, UpdatePattern))
            {
                UpdateInfo info;
                try { info = ReadZipInfo(zip); }
                catch (Exception) { continue; } // 받는 중이거나 깨진 파일
                if (info?.createdAt == null) continue;
                if (installed?.createdAt != null && string.CompareOrdinal(info.createdAt, installed.createdAt) <= 0) continue;
                if (bestInfo != null && string.CompareOrdinal(info.createdAt, bestInfo.createdAt) <= 0) continue;
                best = zip;
                bestInfo = info;
            }

            var now = installed?.createdAt == null ? "설치본 정보 없음" : $"설치본 {installed.createdAt} ({installed.paintWorld} · {installed.paninting})";
            _updateZip = best;
            _updateText = best == null
                ? $"새 업데이트 없음 · {now}"
                : $"새 업데이트 {bestInfo.createdAt} ({bestInfo.paintWorld} · {bestInfo.paninting})\n{Path.GetFileName(best)} · {now}";
        }

        // Taildrop으로 받아 대기 중인 파일을 내려받기 폴더로 꺼낸다 (이미 자동 저장됐으면 할 일 없음).
        private static void TailscaleGet(string folder)
        {
            var exe = "tailscale";
            var installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tailscale", "tailscale.exe");
            if (File.Exists(installed)) exe = installed;
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(exe, $"file get --conflict=rename \"{folder}\"")
                       {
                           UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                       }))
                {
                    if (p != null && !p.WaitForExit(20000)) p.Kill();
                }
            }
            catch (Exception) { } // Tailscale이 없어도 손으로 넣은 zip은 찾는다
        }

        private static UpdateInfo ReadInfo(string path) =>
            File.Exists(path) ? JsonUtility.FromJson<UpdateInfo>(File.ReadAllText(path)) : null;

        private static UpdateInfo ReadZipInfo(string zip)
        {
            using (var archive = new ZipArchive(File.OpenRead(zip), ZipArchiveMode.Read))
            {
                var entry = archive.GetEntry(InfoEntry);
                if (entry == null) return null;
                using (var reader = new StreamReader(entry.Open())) return JsonUtility.FromJson<UpdateInfo>(reader.ReadToEnd());
            }
        }

        private void StartUpdate(string zip)
        {
            if (_updateStarting || _updateRoot == null) return;
            var source = Path.Combine(_updateRoot, "GameServer", "server_update.ps1");
            // 스크립트 자신도 덮어써지므로 임시 폴더 사본으로 실행한다
            var script = Path.Combine(Path.GetTempPath(), $"pw-server-update-{Guid.NewGuid():N}.ps1");
            try
            {
                File.Copy(source, script, true);
                var pid = Process.GetCurrentProcess().Id;
                Process.Start(new ProcessStartInfo("powershell.exe",
                    $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Zip \"{zip}\" -Root \"{_updateRoot}\" -WaitPid {pid}")
                {
                    UseShellExecute = true, WorkingDirectory = Path.GetTempPath(),
                });
            }
            catch (Exception e)
            {
                _updateText = "업데이트를 시작하지 못했습니다: " + e.Message;
                Debug.LogError("[ServerConsole] " + _updateText);
                return;
            }

            _updateStarting = true;
            Debug.Log($"[ServerConsole] 업데이트 시작: {zip}");
            Application.Quit(); // OnApplicationQuit에서 캐릭터 서버를 끈다
        }
    }
}
