using JobExperienceWorld.Player;
using JobExperienceWorld.UI;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Maze
{
    public class MazeGoalPanel : MonoBehaviour
    {
        private OVRCameraRig _rig;
        private Canvas _canvas;
        private Text _label;
        private float _highlightUntil;
        private string _last;

        private void Awake() => _rig = GetComponent<OVRCameraRig>();

        private void LateUpdate()
        {
            var goal = ZoneGoal.Text;
            if (goal.Length == 0 || _rig == null)
            {
                if (_canvas != null) _canvas.enabled = false;
                _last = null;
                return;
            }

            if (_canvas == null) Build();
            var hand = ControlSettings.OffHandAnchor(_rig);
            var pos = hand.position + Vector3.up * 0.17f;
            _canvas.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pos - _rig.centerEyeAnchor.position));
            _canvas.enabled = true;
            if (goal != _last)
            {
                _last = goal;
                _label.text = goal.Replace(" · ", "\n").Replace("! ", "!\n").Replace(": ", ":\n");
                _highlightUntil = Time.unscaledTime + 0.6f;
            }
            _label.color = Time.unscaledTime < _highlightUntil ? UiPalette.Warning : UiPalette.Text;
        }

        private void Build()
        {
            var go = new GameObject("MazeGoal", typeof(RectTransform), typeof(Canvas), typeof(Image));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(1140, 310);
            rect.localScale = Vector3.one * 0.0002f;
            var back = go.GetComponent<Image>();
            back.color = UiPalette.Bg;
            back.raycastTarget = false;
            _label = new GameObject("Goal", typeof(RectTransform)).AddComponent<Text>();
            _label.transform.SetParent(rect, false);
            _label.rectTransform.sizeDelta = rect.sizeDelta;
            _label.font = UiFeedback.Regular;
            _label.fontSize = 80;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.raycastTarget = false;
        }
    }
}
