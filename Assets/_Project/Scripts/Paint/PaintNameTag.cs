using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 다른 플레이어 머리 위 이름표: 별명(그 사람 물감 색) + HP 바. 아레나 안에서만 보이고 항상 나를 향한다.
    /// 화면이 있는 기기에서 PaintPlayerState가 다른 사람마다 하나씩 만든다.
    /// </summary>
    public class PaintNameTag : MonoBehaviour
    {
        private const float HeightAboveHead = 0.42f; // 아바타 크기 1 기준 (머리 위)

        private PaintPlayerState _state;
        private Text _name;
        private RectTransform _hpFill;
        private Image _hpImage;
        private Canvas _canvas;
        private Transform _avatar;
        private Camera _camera;
        private string _lastName;
        private int _lastColor = -1;

        public static PaintNameTag Create(PaintPlayerState state)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root = new GameObject($"NameTag_{state.OwnerClientId}", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(600f, 160f);
            rect.localScale = Vector3.one * 0.001f; // 0.6 m × 0.16 m

            var tag = root.AddComponent<PaintNameTag>();
            tag._state = state;
            tag._canvas = canvas;
            tag._avatar = state.transform.Find("Avatar");

            tag._name = UiText(rect, font, 70, new Vector2(0f, 0.38f), Vector2.one);
            tag._name.fontStyle = FontStyle.Bold;
            var outline = tag._name.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
            outline.effectDistance = new Vector2(3f, -3f);

            // HP 바: 어두운 배경 + 왼쪽부터 채우는 막대
            var back = UiImage(rect, new Color(0f, 0f, 0f, 0.6f));
            Anchor(back.rectTransform, new Vector2(0.15f, 0.05f), new Vector2(0.85f, 0.3f));
            tag._hpImage = UiImage(back.rectTransform, new Color(0.3f, 0.9f, 0.4f));
            tag._hpFill = tag._hpImage.rectTransform;
            Anchor(tag._hpFill, Vector2.zero, Vector2.one);
            return tag;
        }

        private void LateUpdate()
        {
            if (_state == null || _state.NetPlayer == null)
            {
                return;
            }

            var player = _state.NetPlayer;
            var arena = PaintArena.Instance;
            var zones = JobExperienceWorld.World.WorldZones.Instance;
            var visible = arena != null && player.Feet != null && arena.Contains(player.Feet.position)
                && (zones == null || zones.ZoneAt(player.Feet.position) == zones.Current); // 다른 구역이면 끈다
            if (_canvas.enabled != visible)
            {
                _canvas.enabled = visible;
            }

            if (!visible)
            {
                return;
            }

            // 머리 위, 나를 향해 (글자가 뒤집히지 않게 카메라와 같은 방향을 본다)
            var scale = _avatar != null ? _avatar.lossyScale.y : 1f;
            transform.position = player.Head.position + Vector3.up * (HeightAboveHead * scale);
            _camera = _camera != null ? _camera : Camera.main;
            if (_camera != null)
            {
                transform.rotation = Quaternion.LookRotation(transform.position - _camera.transform.position);
            }

            var name = _state.IsDown ? $"{player.DisplayName} (다운)" : player.DisplayName;
            if (name != _lastName || _state.ColorIndex != _lastColor)
            {
                _lastName = name;
                _lastColor = _state.ColorIndex;
                _name.text = name;
                _name.color = PaintPalette.Colors[_state.ColorIndex];
            }

            var hp = Mathf.Clamp01(_state.Hp / (float)PaintPlayerState.MaxHp);
            _hpFill.anchorMax = new Vector2(hp, 1f);
            _hpImage.color = Color.Lerp(new Color(1f, 0.3f, 0.25f), new Color(0.3f, 0.9f, 0.4f), hp);
        }

        private static Text UiText(RectTransform parent, Font font, int size, Vector2 min, Vector2 max)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            Anchor(text.rectTransform, min, max);
            return text;
        }

        private static Image UiImage(RectTransform parent, Color color)
        {
            var go = new GameObject("Image", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
