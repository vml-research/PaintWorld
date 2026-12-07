using JobExperienceWorld.Network;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 아레나 앞 로비의 무기 거치대 판: 6종 버튼(이름 + 설명)을 누르면 내 무기가 바뀐다. 지금 무기 버튼을 강조한다.
    /// 버튼 앞에는 그 무기 모양이 천천히 돈다 (표시용, 충돌 없음). 버튼은 템플릿을 복제해 실행할 때 만든다.
    /// </summary>
    public class PaintWeaponPanel : MonoBehaviour
    {
        private const int DisplayColor = 11; // 흰색
        private const int DisplayDark = 12;  // 검정

        [SerializeField] private RectTransform _grid;
        [SerializeField] private Button _buttonTemplate;
        [SerializeField] private Text _statusText;

        private Outline[] _outlines;
        private Image[] _images;
        private Transform[] _models;
        private PaintPlayerState _state;
        private int _shownWeapon = -2;

        private void Awake()
        {
            _buttonTemplate.gameObject.SetActive(false);
            _outlines = new Outline[PaintWeapons.Count];
            _images = new Image[PaintWeapons.Count];
            for (var i = 0; i < PaintWeapons.Count; i++)
            {
                var weapon = (PaintWeaponType)i;
                var spec = PaintWeapons.Get(weapon);
                var button = Instantiate(_buttonTemplate, _grid);
                button.name = $"Weapon_{weapon}";
                button.gameObject.SetActive(true);
                button.GetComponentInChildren<Text>().text = $"<b>{i + 1}. {spec.Name}</b>\n<size=40>{spec.Description}</size>";
                button.onClick.AddListener(() => Choose(weapon));
                _images[i] = button.image;
                _outlines[i] = button.gameObject.AddComponent<Outline>();
                _outlines[i].effectColor = new Color(1f, 0.85f, 0.2f);
                _outlines[i].effectDistance = new Vector2(10f, -10f);
                _outlines[i].enabled = false;
            }
        }

        // 버튼 위치가 정해진 뒤 무기 모양을 버튼 앞에 놓는다
        private void Start()
        {
            var arena = PaintArena.Instance;
            if (arena == null || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            var color = arena.BallMaterial(DisplayColor);
            var dark = arena.BallMaterial(DisplayDark);
            _models = new Transform[PaintWeapons.Count];
            for (var i = 0; i < PaintWeapons.Count; i++)
            {
                var weapon = (PaintWeaponType)i;
                var model = PaintWeapons.BuildModel(weapon, color, dark, out _, out _);
                model.transform.localScale = Vector3.one * (weapon == PaintWeaponType.Mop ? 0.45f : 1.25f);
                if (weapon == PaintWeaponType.Mop)
                    model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

                // 버튼 위쪽 절반 앞 (판 앞으로 15 cm)
                var rect = (RectTransform)_images[i].transform;
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                var top = (corners[1] + corners[2]) / 2f;
                var center = (corners[0] + corners[2]) / 2f;
                model.transform.SetParent(transform, true);
                model.transform.position = Vector3.Lerp(center, top, 0.45f) - transform.forward * 0.15f;
                _models[i] = model.transform;
            }
        }

        private void Choose(PaintWeaponType weapon)
        {
            var state = LocalState();
            if (state != null)
            {
                state.RequestWeapon(weapon);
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
            if (_models != null)
            {
                var spin = Quaternion.Euler(0f, Time.time * 40f, 0f);
                for (var i = 0; i < _models.Length; i++)
                {
                    _models[i].rotation = spin * (i == (int)PaintWeaponType.Mop ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity);
                }
            }

            var state = LocalState();
            var weapon = state != null ? (int)state.Weapon : -1;
            if (weapon == _shownWeapon)
            {
                return;
            }

            _shownWeapon = weapon;
            for (var i = 0; i < _outlines.Length; i++)
            {
                _outlines[i].enabled = i == weapon;
                _images[i].color = i == weapon ? new Color(0.95f, 0.6f, 0.2f) : new Color(0.25f, 0.45f, 0.8f);
            }

            _statusText.text = weapon < 0
                ? "서버에 연결되면 무기를 고를 수 있어요"
                : $"지금 무기: <b>{PaintWeapons.Get(weapon).Name}</b>  (버튼을 눌러 바꾸기)";
        }
    }
}
