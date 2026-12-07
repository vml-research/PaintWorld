using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using JobExperienceWorld.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

/// <summary>
/// 설명 영상용 Play 화면 녹화. 메인 카메라를 게임 시간 30fps로 프레임마다 1920×1080 JPG로 저장하고,
/// Stop 때 ffmpeg로 Builds/Video/clips/{장면}.mp4를 만든다 → tools/video/make_video.py가 그 장면 화면으로 쓴다.
/// Unity Recorder는 녹화 중 에디터를 초당 1~7프레임으로 늦춰서 쓰지 않는다 (2026-11-16).
/// 카메라만 찍으므로 데스크톱 OnGUI 글자는 안 나온다. 사용법·MCP 호출 예: docs/video/README.md
/// </summary>
public static class VideoCapture
{
    private const int Width = 1920, Height = 1080, Fps = 30;

    private static readonly string VideoDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Video"));
    private static readonly List<(float time, Action action)> Events = new List<(float, Action)>();

    private static string _scene, _frameDir;
    private static int _frames, _lastFrame = -1;
    private static float _stopAt = float.MaxValue;
    private static RenderTexture _rt;
    private static Texture2D _tex;
    private static volatile bool _encoding;

    private static OVRCameraRig _rig;
    private static Vector3[] _path;
    private static Vector2[] _look; // (pitch, yaw)
    private static float _pathStart, _pathSeconds;
    private static bool _locomotionWasOn;

    public static bool IsRecording => _scene != null;
    public static bool IsEncoding => _encoding;

    /// <summary>녹화 시작. seconds > 0이면 그만큼(게임 시간) 뒤 저절로 Stop.</summary>
    public static string Start(string scene, float seconds = 0f)
    {
        if (!EditorApplication.isPlaying) return "Play 중이 아님: 먼저 Play";
        if (IsRecording) Stop();

        _frameDir = Path.Combine(VideoDir, "frames", scene);
        if (Directory.Exists(_frameDir)) Directory.Delete(_frameDir, true);
        Directory.CreateDirectory(_frameDir);
        _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        _tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        Time.captureFramerate = Fps; // 캡처가 느려도 영상은 정상 속도
        _scene = scene;
        _frames = 0;
        _lastFrame = -1;
        _stopAt = seconds > 0f ? Time.time + seconds : float.MaxValue;
        return $"녹화 중: {scene}";
    }

    /// <summary>녹화 끝 → 백그라운드 ffmpeg로 clips/{장면}.mp4 (끝나면 Console 로그, 프레임 폴더 삭제).</summary>
    public static string Stop()
    {
        if (!IsRecording) return "녹화 중 아님";
        var scene = _scene;
        var frameDir = _frameDir;
        var frames = _frames;
        _scene = null;
        Time.captureFramerate = 0;
        UnityEngine.Object.Destroy(_rt);
        UnityEngine.Object.Destroy(_tex);
        if (frames == 0) return "프레임 없음";

        var ffmpeg = FindOnPath("ffmpeg.exe");
        if (ffmpeg == null) return $"ffmpeg 없음: 프레임만 {frameDir}";
        var output = Path.Combine(VideoDir, "clips", scene + ".mp4");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var process = new Process
        {
            StartInfo = new ProcessStartInfo(ffmpeg,
                $"-v error -y -framerate {Fps} -i %05d.jpg -c:v libx264 -preset medium -crf 18 -pix_fmt yuv420p \"{output}\"")
            {
                WorkingDirectory = frameDir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
            },
            EnableRaisingEvents = true
        };
        process.Exited += (_, __) =>
        {
            var error = process.StandardError.ReadToEnd();
            if (process.ExitCode == 0)
            {
                Directory.Delete(frameDir, true);
                Debug.Log($"[VideoCapture] 저장 {output} ({frames / (float)Fps:F1}초)");
            }
            else
            {
                Debug.LogError($"[VideoCapture] ffmpeg 실패 {process.ExitCode}: {error} (프레임은 {frameDir})");
            }
            _encoding = false;
        };
        _encoding = true;
        process.Start();
        return $"인코딩 중: {output} ({frames}프레임)";
    }

    /// <summary>지금부터 seconds(게임 시간) 뒤에 action 실행 (예: 버튼 누르기·쏘기).</summary>
    public static void At(float seconds, Action action) => Events.Add((Time.time + seconds, action));

    /// <summary>
    /// 눈(카메라) 위치를 positions 사이로 seconds 동안 부드럽게 옮긴다 (점 1개면 고정). pitchYaw = (아래로 숙임, 방향) 도.
    /// 이동 중에는 PlayerLocomotion을 꺼서 Local이 null → 총·손 카메라는 VR 손 경로를 쓰니 SetHand로 손을 둔다.
    /// </summary>
    public static string Fly(Vector3[] positions, Vector2[] pitchYaw, float seconds)
    {
        if (!EditorApplication.isPlaying) return "Play 중이 아님";
        if (positions.Length == 0 || positions.Length != pitchYaw.Length) return "positions·pitchYaw 개수가 다름";
        _rig = UnityEngine.Object.FindFirstObjectByType<OVRCameraRig>();
        if (_rig == null) return "OVRCameraRig 없음";
        if (_path == null)
        {
            var locomotion = _rig.GetComponent<PlayerLocomotion>();
            _locomotionWasOn = locomotion != null && locomotion.enabled;
            SetLocomotion(false);
            RenderPipelineManager.beginContextRendering += ApplyPath;
        }
        _path = positions;
        _look = pitchYaw;
        _pathStart = Time.time;
        _pathSeconds = Mathf.Max(0.01f, seconds);
        return "카메라 경로 설정";
    }

    /// <summary>Fly를 끝내고 이동을 되돌린다.</summary>
    public static void Land()
    {
        if (_path == null) return;
        RenderPipelineManager.beginContextRendering -= ApplyPath;
        _path = null;
        if (_rig != null && _locomotionWasOn) SetLocomotion(true);
    }

    /// <summary>주로 쓰는 손(오른손) 위치를 눈 기준으로 둔다. 예: 총 (0.17,-0.24,0.4)/(-3,-5,0), 손 카메라 (0.06,-0.09,0.24)/(-6,-4,0).</summary>
    public static void SetHand(Vector3 localPosition, Vector3 euler)
    {
        var rig = UnityEngine.Object.FindFirstObjectByType<OVRCameraRig>();
        if (rig == null) return;
        rig.rightHandAnchor.localPosition = localPosition; // 데스크톱에선 추적이 없어 덮어써지지 않는다
        rig.rightHandAnchor.localRotation = Quaternion.Euler(euler);
    }

    private static void SetLocomotion(bool on)
    {
        var locomotion = _rig.GetComponent<PlayerLocomotion>();
        if (locomotion != null) locomotion.enabled = on;
        var controller = _rig.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = on;
    }

    // 렌더 직전에 매번 적용 → Update에서 무엇이 움직여도 화면은 경로대로
    private static void ApplyPath(ScriptableRenderContext context, List<Camera> cameras)
    {
        var eye = Camera.main;
        if (_rig == null || eye == null || _path == null) return;
        int i = 0;
        float f = 0f;
        if (_path.Length > 1)
        {
            var u = Mathf.Clamp01((Time.time - _pathStart) / _pathSeconds) * (_path.Length - 1);
            i = Mathf.Min((int)u, _path.Length - 2);
            f = Mathf.SmoothStep(0f, 1f, u - i);
        }
        var j = Mathf.Min(i + 1, _path.Length - 1);
        _rig.transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(_look[i].y, _look[j].y, f), 0f);
        eye.transform.parent.localRotation = Quaternion.Euler(Mathf.LerpAngle(_look[i].x, _look[j].x, f), 0f, 0f);
        _rig.transform.position += Vector3.Lerp(_path[i], _path[j], f) - eye.transform.position;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        for (var k = Events.Count - 1; k >= 0; k--)
        {
            if (Time.time < Events[k].time) continue;
            var action = Events[k].action;
            Events.RemoveAt(k);
            try { action(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        if (!IsRecording || Time.frameCount == _lastFrame) return;
        _lastFrame = Time.frameCount;
        if (Time.time >= _stopAt)
        {
            Debug.Log("[VideoCapture] " + Stop());
            return;
        }
        var eye = Camera.main;
        if (eye == null) return;

        var target = eye.targetTexture;
        eye.targetTexture = _rt;
        eye.aspect = (float)Width / Height;
        eye.Render();
        eye.targetTexture = target;
        eye.ResetAspect();
        var active = RenderTexture.active;
        RenderTexture.active = _rt;
        _tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        RenderTexture.active = active;
        File.WriteAllBytes(Path.Combine(_frameDir, _frames.ToString("D5") + ".jpg"), _tex.EncodeToJPG(92));
        _frames++;
    }

    // winget으로 깐 ffmpeg는 Unity를 켠 뒤 생긴 PATH에 있을 수 있어 시스템·사용자 PATH를 다시 읽는다
    private static string FindOnPath(string exe)
    {
        var path = string.Join(";", Environment.GetEnvironmentVariable("PATH"),
            Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine),
            Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User));
        foreach (var dir in path.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var full = Path.Combine(dir.Trim().Trim('"'), exe);
            if (File.Exists(full)) return full;
        }
        return null;
    }

    // 도메인 리로드가 꺼져 있어 정적 상태가 Play 사이에 남는다 → Play가 끝나면 녹화·경로·예약을 닫는다
    [InitializeOnLoadMethod]
    private static void Init()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.ExitingPlayMode) return;
            if (IsRecording) Stop();
            Land();
            Events.Clear();
        };
    }
}
