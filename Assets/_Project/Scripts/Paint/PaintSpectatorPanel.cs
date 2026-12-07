using JobExperienceWorld.Network;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Paint
{
    /// <summary>관전석에서 부활 위치를 고르고 부활하거나 로비로 나가는 판.</summary>
    public class PaintSpectatorPanel : MonoBehaviour
    {
        [SerializeField] private Text _statusText;
        [SerializeField] private Button[] _areaButtons;
        [SerializeField] private Button _respawnButton;
        [SerializeField] private Button _leaveButton;

        private Outline[] _outlines;
        private PaintPlayerState _state;
        private byte _area;

        private void Awake()
        {
            _outlines = new Outline[_areaButtons.Length];
            for (var i = 0; i < _areaButtons.Length; i++)
            {
                var area = (byte)i;
                _areaButtons[i].onClick.AddListener(() => Choose(area));
                var outline = _areaButtons[i].gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(1f, 0.85f, 0.2f);
                outline.effectDistance = new Vector2(10f, -10f);
                _outlines[i] = outline;
            }

            _respawnButton.onClick.AddListener(() => LocalState()?.RequestRespawn());
            _leaveButton.onClick.AddListener(() => LocalState()?.RequestLeave());
        }

        private PaintPlayerState LocalState()
        {
            if (_state == null && NetworkPlayer.Local != null)
            {
                _state = NetworkPlayer.Local.GetComponent<PaintPlayerState>();
                _area = 0;
            }

            return _state != null && _state.IsSpawned ? _state : null;
        }

        private void Choose(byte area)
        {
            var state = LocalState();
            if (state != null)
            {
                _area = area;
                state.RequestRespawnArea(area);
            }
        }

        private void Update()
        {
            var state = LocalState();
            var down = state != null && state.IsDown;
            if (state != null)
            {
                _area = state.RespawnArea;
            }

            var elapsed = down ? Time.time - state.DownSince : 0f;
            var remaining = PaintPlayerState.DownDuration - elapsed;
            _respawnButton.interactable = down && remaining <= 0f;
            _leaveButton.interactable = down;
            for (var i = 0; i < _outlines.Length; i++)
            {
                _areaButtons[i].interactable = state != null;
                _outlines[i].enabled = i == _area;
                _areaButtons[i].image.color = i == _area ? new Color(0.95f, 0.6f, 0.2f) : new Color(0.25f, 0.45f, 0.8f);
            }

            _statusText.text = !down ? "관전석 — 아래 경기를 구경해요"
                : remaining > 0f ? $"다운! {Mathf.CeilToInt(remaining)}초 뒤 부활할 수 있어요"
                : $"색·무기를 고르고 부활하기를 누르세요\n{Mathf.Max(0, Mathf.CeilToInt(PaintPlayerState.AutoRespawnDelay - elapsed))}초 뒤 자동 부활";
        }
    }
}
