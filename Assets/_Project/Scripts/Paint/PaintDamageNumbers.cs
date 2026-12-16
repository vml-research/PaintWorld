using JobExperienceWorld.UI;
using System.Collections;
using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>쏜 사람에게만 보이는 데미지 숫자. 아레나가 화면 있는 기기에만 붙인다.</summary>
    public class PaintDamageNumbers : MonoBehaviour
    {
        private const int PoolSize = 12;
        private const float Life = 0.8f;
        private const float MergeTime = 0.15f;
        private const float PopTime = 0.12f, FadeTime = 0.25f, ShadowAlpha = 0.6f;
        private const float Rise = 0.5f, ShadowDepth = 0.001f, ShadowOffset = 0.04f;
        private const float InitialPop = 1.4f, MergePop = 1.25f, MediumSize = 1.25f, LargeSize = 1.5f;
        private const int FontSize = 48, DownFontSize = 34;
        private readonly Number[] _pool = new Number[PoolSize];
        private OVRCameraRig _rig;
        private Camera _camera;

        private class Number
        {
            public TextMesh Text;
            public TextMesh Shadow;
            public ulong Target;
            public int Damage;
            public bool Downed;
            public float Start = -10f, LastHit;
            public float Pop;
            public Vector3 Position;
        }

        private void Awake()
        {
            _rig = FindAnyObjectByType<OVRCameraRig>();
            _camera = Camera.main;
            var font = UiFeedback.Regular;
            for (var i = 0; i < _pool.Length; i++)
            {
                var go = new GameObject("DamageNumber");
                go.transform.SetParent(transform, false);
                var text = go.AddComponent<TextMesh>();
                text.font = font;
                text.fontSize = FontSize;
                text.characterSize = 1f;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = font.material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                var shadowObject = new GameObject("DamageShadow");
                shadowObject.transform.SetParent(go.transform, false);
                var shadow = shadowObject.AddComponent<TextMesh>();
                shadow.font = font;
                shadow.fontSize = FontSize;
                shadow.characterSize = 1f;
                shadow.anchor = TextAnchor.MiddleCenter;
                shadow.alignment = TextAlignment.Center;
                var shadowRenderer = shadowObject.GetComponent<MeshRenderer>();
                shadowRenderer.sharedMaterial = font.material;
                shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shadowRenderer.receiveShadows = false;
                text.richText = shadow.richText = true;
                go.SetActive(false);
                _pool[i] = new Number { Text = text, Shadow = shadow };
            }
        }

        public void Show(ulong target, Transform part, Vector3 localPoint, byte damage, bool downed, float delay)
        {
            StartCoroutine(ShowLater(target, part, localPoint, damage, downed, delay));
        }

        private IEnumerator ShowLater(ulong target, Transform part, Vector3 localPoint, byte damage, bool downed, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (part == null) yield break;
            Number item = null;
            foreach (var number in _pool)
            {
                if (number.Text.gameObject.activeSelf && number.Target == target && Time.time - number.LastHit <= MergeTime)
                {
                    item = number;
                    break;
                }
            }
            var merge = item != null;
            if (item == null)
            {
                item = _pool[0];
                foreach (var number in _pool)
                {
                    if (!number.Text.gameObject.activeSelf) { item = number; break; }
                    if (number.Start < item.Start) item = number;
                }
            }
            item.Target = target;
            item.Damage = merge ? item.Damage + damage : damage;
            item.Downed = downed || (merge && item.Downed);
            item.Start = item.LastHit = Time.time;
            item.Pop = merge ? MergePop : InitialPop;
            item.Position = part.TransformPoint(localPoint);
            var downLine = item.Downed ? $"\n<size={DownFontSize}>다운!</size>" : "";
            item.Shadow.text = item.Damage + downLine;
            item.Text.text = item.Shadow.text;
            item.Text.gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            var eye = _rig != null ? _rig.centerEyeAnchor : _camera != null ? _camera.transform : null;
            foreach (var number in _pool)
            {
                if (!number.Text.gameObject.activeSelf) continue;
                var elapsed = Time.time - number.Start;
                var age = elapsed / Life;
                if (age >= 1f) { number.Text.gameObject.SetActive(false); continue; }
                Color color = number.Downed ? UiPalette.Danger : number.Damage >= 40 ? UiPalette.Warning : UiPalette.Text;
                color.a = 1f - Mathf.Pow(Mathf.Clamp01((elapsed - Life + FadeTime) / FadeTime), 3f);
                number.Text.color = color;
                number.Shadow.color = UiPalette.Alpha(UiPalette.TextShadow, color.a * ShadowAlpha);
                var t = number.Text.transform;
                t.position = number.Position + Vector3.up * (Rise * Ease(age));
                if (eye == null) continue;
                t.rotation = Quaternion.LookRotation(t.position - eye.position);
                var size = number.Damage >= 40 ? LargeSize : number.Damage >= 20 ? MediumSize : 1f;
                var pop = Mathf.Lerp(number.Pop, 1f, Ease(elapsed / PopTime));
                var scale = Mathf.Max(0.08f, Vector3.Distance(eye.position, t.position) * 0.035f) * size * pop;
                t.localScale = Vector3.one * scale;
                number.Shadow.transform.localPosition = new Vector3(0f, -ShadowOffset, ShadowDepth / scale);
            }
        }

        private static float Ease(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
    }
}
