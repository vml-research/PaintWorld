using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// 색칠 앱 영상용 입력 흉내. 좌표는 Unity 화면 좌표(왼쪽 아래 0,0) → 바탕화면 = (OX + ux, OY - uy)
public static class Drv
{
    public static int OX = 170, OY = 1012;
    static Stopwatch _sw = new Stopwatch();
    static double _x, _y;

    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct INPUT
    {
        [FieldOffset(0)] public uint type;
        // MOUSEINPUT
        [FieldOffset(8)] public int dx;
        [FieldOffset(12)] public int dy;
        [FieldOffset(16)] public int mouseData;
        [FieldOffset(20)] public uint mFlags;
        // KEYBDINPUT (같은 공용체 자리)
        [FieldOffset(8)] public ushort wVk;
        [FieldOffset(10)] public ushort wScan;
        [FieldOffset(12)] public uint kFlags;
    }

    const uint MOVE = 0x1, LDOWN = 0x2, LUP = 0x4, RDOWN = 0x8, RUP = 0x10, WHEEL = 0x800, ABS = 0x8000, VDESK = 0x4000;
    const uint KEYUP = 0x2, UNICODE = 0x4;

    static void Mouse(uint flags, int data = 0)
    {
        var i = new INPUT[1];
        i[0].type = 0; i[0].mFlags = flags; i[0].mouseData = data;
        SendInput(1, i, Marshal.SizeOf(typeof(INPUT)));
    }

    // 절대 좌표 이동 (가상 바탕화면 3840x1080 기준 0~65535)
    static void MoveAbs(double sx, double sy)
    {
        var i = new INPUT[1];
        i[0].type = 0;
        i[0].dx = (int)Math.Round(sx * 65535.0 / (3840 - 1));
        i[0].dy = (int)Math.Round(sy * 65535.0 / (1080 - 1));
        i[0].mFlags = MOVE | ABS | VDESK;
        SendInput(1, i, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void Begin() { timeBeginPeriod(1); _sw.Restart(); }
    public static double T { get { return _sw.Elapsed.TotalSeconds; } }
    public static void At(double t) { while (T < t) Thread.Sleep(1); }

    public static void Jump(double ux, double uy) { _x = ux; _y = uy; MoveAbs(OX + ux, OY - uy); }

    /// <summary>ms 동안 부드럽게 (smoothstep) 옮긴다.</summary>
    public static void Move(double ux, double uy, int ms)
    {
        double x0 = _x, y0 = _y; var sw = Stopwatch.StartNew();
        while (true)
        {
            double k = Math.Min(1.0, sw.Elapsed.TotalMilliseconds / Math.Max(1, ms));
            double e = k * k * (3 - 2 * k);
            MoveAbs(OX + x0 + (ux - x0) * e, OY - (y0 + (uy - y0) * e));
            if (k >= 1) break;
            Thread.Sleep(8);
        }
        _x = ux; _y = uy;
    }

    public static void Down(int b = 0) { Mouse(b == 0 ? LDOWN : RDOWN); }
    public static void Up(int b = 0) { Mouse(b == 0 ? LUP : RUP); }
    public static void Click(double ux, double uy, int ms = 350) { Move(ux, uy, ms); Thread.Sleep(60); Down(); Thread.Sleep(70); Up(); }
    public static void Wheel(int notches, int gapMs = 110)
    {
        for (int n = 0; n < Math.Abs(notches); n++) { Mouse(WHEEL, 120 * Math.Sign(notches)); Thread.Sleep(gapMs); }
    }

    static void Key(ushort vk, bool up)
    {
        var i = new INPUT[1];
        i[0].type = 1; i[0].wVk = vk; i[0].wScan = (ushort)MapVirtualKey(vk, 0); i[0].kFlags = (up ? KEYUP : 0) | 0x8; // 스캔 코드로 보내야 Unity Input System이 받음
        SendInput(1, i, Marshal.SizeOf(typeof(INPUT)));
    }

    public static void Ctrl(char key)
    {
        Key(0x11, false); Thread.Sleep(40); Key(key, false); Thread.Sleep(60); Key(key, true); Thread.Sleep(40); Key(0x11, true);
    }

    public static void Type(string s, int gapMs = 160)
    {
        foreach (char c in s)
        {
            var i = new INPUT[2];
            i[0].type = 1; i[0].wScan = c; i[0].kFlags = UNICODE;
            i[1].type = 1; i[1].wScan = c; i[1].kFlags = UNICODE | KEYUP;
            SendInput(2, i, Marshal.SizeOf(typeof(INPUT)));
            Thread.Sleep(gapMs);
        }
    }
}
