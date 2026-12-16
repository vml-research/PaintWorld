using UnityEngine;

namespace JobExperienceWorld.UI
{
    /// <summary>
    /// uGUI·OnGUI가 쓰는 UI 색 (지시서 051). UI Toolkit의 Theme/Tokens.uss `--color-*`와 같은 값이다.
    /// 필드 이름 = 토큰 이름을 PascalCase로 (`--color-text-muted` → TextMuted). EditMode 테스트 UiPaletteTests가 두 값이 같은지 확인하므로
    /// 색을 바꾸면 Tokens.uss와 여기를 함께 고친다. 기준과 쓰는 곳은 docs/design/ui-guide.md.
    /// 물감 색(PaintPalette)·월드 재질 색은 UI 색이 아니라 여기에 두지 않는다.
    /// </summary>
    public static class UiPalette
    {
        // 깊이 층: Well(가장 어두움) < Bg < Surface < Raised
        public static readonly Color32 Bg = new Color32(0x11, 0x1b, 0x2b, 0xff);
        public static readonly Color32 Well = new Color32(0x0a, 0x11, 0x1d, 0xff);
        public static readonly Color32 Surface = new Color32(0x1b, 0x2b, 0x41, 0xff);
        public static readonly Color32 Raised = new Color32(0x26, 0x3d, 0x58, 0xff);
        public static readonly Color32 Hover = new Color32(0x35, 0x54, 0x79, 0xff);
        public static readonly Color32 Selected = new Color32(0x24, 0x44, 0x66, 0xff);
        public static readonly Color32 BorderSubtle = new Color32(0x32, 0x47, 0x60, 0xff);
        public static readonly Color32 BorderStrong = new Color32(0x40, 0x56, 0x73, 0xff);

        public static readonly Color32 Text = new Color32(0xf4, 0xf9, 0xff, 0xff);
        public static readonly Color32 TextMuted = new Color32(0xaf, 0xc1, 0xd8, 0xff);
        /// <summary>밝은 칠(Accent·Positive·Danger 버튼) 위 글자</summary>
        public static readonly Color32 OnFill = new Color32(0x0a, 0x11, 0x1d, 0xff);

        // 뜻이 있는 색: 색만으로 뜻을 전하지 않는다 (글자·아이콘·모양을 같이)
        public static readonly Color32 Accent = new Color32(0x70, 0xcc, 0xff, 0xff);
        public static readonly Color32 Positive = new Color32(0x79, 0xe5, 0xa5, 0xff);
        public static readonly Color32 Warning = new Color32(0xff, 0xcf, 0x82, 0xff);
        public static readonly Color32 Danger = new Color32(0xff, 0x8a, 0x7a, 0xff);
        public static readonly Color32 Disabled = new Color32(0x7d, 0x8f, 0xa6, 0xff);
        public static readonly Color32 Live = new Color32(0xff, 0x4d, 0x5e, 0xff);

        // 월드 판 공용 나무 틀과 양피지
        public static readonly Color32 Paper = new Color32(0xf8, 0xe8, 0xc1, 0xff);
        public static readonly Color32 PaperShade = new Color32(0xe7, 0xc6, 0x8c, 0xff);
        public static readonly Color32 Wood = new Color32(0x65, 0x3b, 0x24, 0xff);
        public static readonly Color32 WoodLight = new Color32(0xad, 0x6c, 0x38, 0xff);
        public static readonly Color32 Ink = new Color32(0x38, 0x24, 0x18, 0xff);
        public static readonly Color32 InkMuted = new Color32(0x63, 0x42, 0x2c, 0xff);
        public static readonly Color32 InkDanger = new Color32(0x95, 0x2f, 0x20, 0xff);

        public static Color Alpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);

        // 반투명: 게임 화면 위 판, 확인창 뒤 어둡게, 막대 바탕, 글자 그림자
        public static readonly Color32 Overlay = new Color32(0x11, 0x1b, 0x2b, 184);      // 0.72
        public static readonly Color32 OverlayStrong = new Color32(0x11, 0x1b, 0x2b, 219); // 0.86
        public static readonly Color32 Scrim = new Color32(0x04, 0x09, 0x12, 173);         // 0.68
        public static readonly Color32 Track = new Color32(0xff, 0xff, 0xff, 46);          // 0.18
        public static readonly Color32 TextShadow = new Color32(0x00, 0x00, 0x00, 217);    // 0.85
    }
}
