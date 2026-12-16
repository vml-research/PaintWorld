using JobExperienceWorld.UI;
using JobExperienceWorld.Network;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 아레나 앞 로비의 색 고르기 판: 16색 버튼을 누르면 내 물감 색이 바뀐다 (다른 사람과 같은 색도 됨).
    /// 버튼은 템플릿을 복제해 실행할 때 만든다. 안내 문구에 내 이름과 지금 색을 보여 주고 지금 색 버튼을 강조한다.
    /// </summary>
    public class PaintLobbyPanel : MonoBehaviour
    {
        [SerializeField] private RectTransform _grid;
        [SerializeField] private Button _buttonTemplate;
        [SerializeField] private Text _statusText;

        private Button[] _buttons;
        private Outline[] _outlines;
        private PaintPlayerState _state;
        private int _shownColor = -1;
        private string _shownName;

        private void Awake()
        {
            _buttonTemplate.gameObject.SetActive(false);
            _buttons = new Button[PaintPalette.Count];
            _outlines = new Outline[PaintPalette.Count];
            for (var i = 0; i < PaintPalette.Count; i++)
            {
                var color = i;
                var button = Instantiate(_buttonTemplate, _grid);
                button.name = $"Color_{PaintPalette.Names[i]}";
                button.gameObject.SetActive(true);
                button.image.color = PaintPalette.Colors[i];
                var label = button.GetComponentInChildren<Text>();
                label.text = PaintPalette.Names[i];
                label.fontStyle = FontStyle.Bold;
                label.color = PaintPalette.Colors[i].grayscale > 0.6f ? UiPalette.OnFill : UiPalette.Text;
                button.onClick.AddListener(() => Choose(color));
                _outlines[i] = button.gameObject.AddComponent<Outline>();
                _outlines[i].effectColor = UiPalette.Ink;
                _outlines[i].effectDistance = new Vector2(8f, -8f);
                _outlines[i].enabled = false;
                _buttons[i] = button;
            }
        }

        private void Choose(int color)
        {
            var state = LocalState();
            if (state != null)
            {
                state.RequestColor(color);
            }
        }

        private PaintPlayerState LocalState()
        {
            if (_state == null && NetworkPlayer.Local != null)
            {
                _state = NetworkPlayer.Local.GetComponent<PaintPlayerState>();
            }

            return _state != null && _state.IsSpawned ? _state : null;
        }

        private void Update()
        {
            var state = LocalState();
            var color = state != null ? state.ColorIndex : -1;
            var name = state != null && state.NetPlayer != null ? state.NetPlayer.DisplayName : null;
            if (color == _shownColor && name == _shownName)
            {
                return;
            }

            _shownColor = color;
            _shownName = name;
            for (var i = 0; i < _outlines.Length; i++)
            {
                _outlines[i].enabled = i == color;
            }

            _statusText.text = color < 0
                ? "서버에 연결되면 색을 고를 수 있어요"
                : $"{name} 님의 물감 색: <color=#{ColorUtility.ToHtmlStringRGB(PaintPalette.Colors[color])}>■</color> {PaintPalette.Names[color]}\n버튼을 눌러 바꿀 수 있어요 (친구와 같은 색도 OK)";
        }
    }
}
