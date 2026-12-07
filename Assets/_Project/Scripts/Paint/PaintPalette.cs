using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 물감 색 16가지. 플레이어는 처음 들어올 때 아무도 안 쓰는 색을 받고(PaintPlayerState), 로비 팔레트에서 자유롭게 바꾼다.
    /// 점수(칠한 %)는 색별로 센다 (TurfManager).
    /// </summary>
    public static class PaintPalette
    {
        public static readonly Color[] Colors =
        {
            new Color(1f, 0.25f, 0.3f),    // 빨강
            new Color(0.2f, 0.55f, 1f),    // 파랑
            new Color(1f, 0.85f, 0.1f),    // 노랑
            new Color(0.25f, 0.85f, 0.35f), // 초록
            new Color(0.75f, 0.35f, 1f),   // 보라
            new Color(1f, 0.55f, 0.1f),    // 주황
            new Color(0.1f, 0.85f, 0.85f), // 청록
            new Color(1f, 0.4f, 0.75f),    // 분홍
            new Color(0.6f, 0.95f, 0.2f),  // 연두
            new Color(0.15f, 0.3f, 0.75f), // 남색
            new Color(0.6f, 0.35f, 0.15f), // 갈색
            new Color(0.95f, 0.95f, 0.95f), // 흰색
            new Color(0.25f, 0.25f, 0.28f), // 검정
            new Color(0.55f, 0.85f, 1f),   // 하늘
            new Color(0.75f, 0.1f, 0.35f), // 자주
            new Color(1f, 0.8f, 0.55f),    // 살구
        };

        public static readonly string[] Names =
        {
            "빨강", "파랑", "노랑", "초록", "보라", "주황", "청록", "분홍",
            "연두", "남색", "갈색", "흰색", "검정", "하늘", "자주", "살구",
        };

        public static int Count => Colors.Length;
    }
}
