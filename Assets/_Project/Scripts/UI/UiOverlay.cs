using UnityEngine;

namespace JobExperienceWorld.UI
{
    // 기존 데스크톱 즉시 모드 HUD. 입력 받는 컨트롤과 분리해 클릭을 가로채지 않는다.
    internal static class UiOverlay
    {
        private static GUIStyle _label;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _label = null;

        public static void Panel(Rect rect)
        {
            var old = GUI.color;
            GUI.color = UiPalette.OverlayStrong;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Label(Rect rect, string text, int size = 18)
        {
            _label ??= new GUIStyle(GUI.skin.label)
            {
                font = UiFeedback.Regular, alignment = TextAnchor.MiddleLeft, richText = false,
                clipping = TextClipping.Clip, normal = { textColor = UiPalette.Text }
            };
            _label.fontSize = size;
            GUI.Label(rect, text, _label);
        }
    }
}
