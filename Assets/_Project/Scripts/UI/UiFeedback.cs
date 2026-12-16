using System.Collections;
using JobExperienceWorld.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace JobExperienceWorld.UI
{
    // 기존 uGUI 버튼의 입력 경로와 onClick은 그대로 둔다.
    [RequireComponent(typeof(Button))]
    public sealed class UiFeedback : MonoBehaviour, IPointerDownHandler
    {
        private OVRInput.Controller _hand;
        private Button _button;
        private static Font _regular, _bold;
        private static AudioClip _click;
        public static Font Regular => _regular != null ? _regular : _regular = Resources.Load<Font>("Fonts/Pretendard-Regular");
        public static Font Bold => _bold != null ? _bold : _bold = Resources.Load<Font>("Fonts/Pretendard-SemiBold");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _regular = _bold = null;
            if (_click != null) Destroy(_click);
            _click = null;
        }

        public static void Attach(Button button)
        {
            button.gameObject.AddComponent<UiFeedback>();
            // ColorTint는 원본 색에 곱해진다. 팔레트 버튼은 실제 물감 색을 유지한다.
            var colors = button.colors;
            colors.colorMultiplier = 1.4f;
            colors.normalColor = colors.selectedColor = Color.white / colors.colorMultiplier;
            colors.highlightedColor = Color.white;
            colors.pressedColor = (Color)UiPalette.Accent / colors.colorMultiplier;
            colors.disabledColor = (Color)UiPalette.Disabled / colors.colorMultiplier;
            colors.fadeDuration = 0.1f;
            button.colors = colors;
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (_button == null) _button = GetComponent<Button>();
            if (!_button.IsInteractable()) return;
            if (_click == null)
            {
                var samples = new float[1323];
                for (var i = 0; i < samples.Length; i++)
                    samples[i] = Mathf.Sin(i * 0.22f) * Mathf.Exp(-i / 210f) * 0.18f;
                _click = AudioClip.Create("UI Click", samples.Length, 1, 22050, false);
                _click.SetData(samples, 0);
            }
            if (Camera.main != null) AudioSource.PlayClipAtPoint(_click, Camera.main.transform.position);
            if (!UnityEngine.XR.XRSettings.isDeviceActive) return;
            _hand = ControlSettings.MainController;
            OVRInput.SetControllerVibration(0.35f, 0.26f, _hand);
            StartCoroutine(Release());
        }

        private IEnumerator Release()
        {
            yield return new WaitForSecondsRealtime(0.055f);
            StopPulse();
        }

        private void OnDisable() => StopPulse();

        private void StopPulse()
        {
            if (_hand == OVRInput.Controller.None) return;
            OVRInput.SetControllerVibration(0f, 0f, _hand);
            _hand = OVRInput.Controller.None;
        }
    }
}
