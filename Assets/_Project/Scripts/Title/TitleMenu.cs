using JobExperienceWorld.UI;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using JobExperienceWorld.Character;
using JobExperienceWorld.Config;
using JobExperienceWorld.Network;
using JobExperienceWorld.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JobExperienceWorld.Title
{
    /// <summary>
    /// 타이틀 메뉴: 캐릭터 서버 목록에서 내 캐릭터를 고르고(미리보기), 왼손잡이·멀미 방지를 정한 뒤 "시작"으로 World에 들어간다.
    /// 게임 서버(NGO)는 World에서 접속하므로, 캐릭터 서버 상태만 표시한다.
    /// 10초간 선택할 캐릭터가 없으면 "캐릭터 없이 입장"을 보여 행사가 멈추지 않게 한다.
    /// 게임 서버로 실행되면(-server 등) 메뉴 없이 바로 World를 불러온다.
    /// </summary>
    public class TitleMenu : MonoBehaviour
    {
        private const float ListRefreshSeconds = 5f;
        private static readonly Color ButtonColor = UiPalette.Raised;
        private static readonly Color SelectedColor = UiPalette.Selected;

        [SerializeField] private string _worldScene = "World";
        [SerializeField] private TitleStage _stage;
        [Tooltip("목록을 한 번도 받지 못한 채 이 시간(초)이 지나면 '캐릭터 없이 입장'을 보인다")]
        [SerializeField] private float _noCharacterAfter = 10f;
        [Tooltip("에디터에서만 사용 (캐릭터 HTTP). World의 NetworkBootstrap._editorServerIpOverride와 같은 값. 비워두면 config.json의 serverIp")]
        [SerializeField] private string _editorServerIpOverride = "127.0.0.1";

        [Header("캐릭터 목록")]
        [SerializeField] private RectTransform _listRoot;
        [Tooltip("목록 버튼 원본 (비활성). 자식에 Text")]
        [SerializeField] private Button _buttonTemplate;
        [SerializeField] private Text _statusText;

        [Header("미리보기")]
        [SerializeField] private CharacterAppearance _previewAppearance;
        [SerializeField] private AvatarAnimator _previewAnimator;
        [SerializeField] private Text _previewLabel;
        [SerializeField] private Transform _previewCenter;

        [Header("설정·시작")]
        [SerializeField] private Button _leftHandedButton;
        [SerializeField] private Text _leftHandedLabel;
        [SerializeField] private Button _vignetteButton;
        [SerializeField] private Text _vignetteLabel;
        [SerializeField] private Button _startButton;
        [SerializeField] private Text _startLabel;
        [SerializeField] private Button _noCharacterButton;

        private readonly Dictionary<int, Button> _buttons = new Dictionary<int, Button>();
        private readonly Dictionary<int, string> _names = new Dictionary<int, string>();
        private CharacterBinding _binding;
        private Coroutine _listRoutine;
        private string _listSignature;
        private float _nextRefresh;
        private float _startedAt;
        private bool _everLoaded;
        private bool _entering, _preselected;
        private int _selected = NetworkPlayer.NoCharacter;

        private void Awake()
        {
            if (NetworkBootstrap.IsServerLaunch())
            {
                Debug.Log("[Title] 게임 서버 실행 → 타이틀 없이 World");
                enabled = false;
                SceneManager.LoadScene(_worldScene);
                return;
            }

            if (_buttonTemplate != null)
            {
                _buttonTemplate.gameObject.SetActive(false);
            }

            // 빌더가 모두 연결한다 (UnityEngine.Object에는 ?.를 쓰지 않는다)
            _leftHandedButton.onClick.AddListener(() => ControlSettings.LeftHanded = !ControlSettings.LeftHanded);
            _vignetteButton.onClick.AddListener(ControlSettings.NextVignetteLevel);
            _startButton.onClick.AddListener(() => Enter(_selected));
            _noCharacterButton.onClick.AddListener(() => Enter(NetworkPlayer.NoCharacter));
            _noCharacterButton.gameObject.SetActive(false);
            ControlSettings.Changed += UpdateSettingLabels;
        }

        private void Start()
        {
            if (!enabled)
            {
                return;
            }

            _startedAt = Time.unscaledTime;
            _nextRefresh = float.MaxValue; // 설정(서버 주소)을 읽은 뒤 첫 목록 요청
            StartCoroutine(LoadConfig());
            _binding = new CharacterBinding(_previewAppearance, () => this != null);
            _binding.Applied += HandlePreviewApplied;
            ShowPreview(false);
            SetPreviewLabel("캐릭터를 골라 주세요");
            UpdateSettingLabels();
            UpdateStartButton();
            SetStatus("캐릭터 서버 연결 중...");
        }

        private void Update()
        {
            if (_entering)
            {
                return;
            }

            if (_listRoutine == null && Time.unscaledTime >= _nextRefresh)
            {
                _listRoutine = StartCoroutine(RefreshList());
            }

            if (_noCharacterButton != null)
            {
                var show = _buttons.Count == 0 && Time.unscaledTime - _startedAt >= _noCharacterAfter;
                if (_noCharacterButton.gameObject.activeSelf != show)
                {
                    _noCharacterButton.gameObject.SetActive(show);
                }
            }
        }

        private void OnDestroy()
        {
            ControlSettings.Changed -= UpdateSettingLabels;
            _binding?.Dispose();
            _binding = null;
        }

        private IEnumerator LoadConfig()
        {
            AppConfig config = null;
            yield return AppConfigLoader.Load(c => config = c);
#if UNITY_EDITOR
            if (config != null && !string.IsNullOrWhiteSpace(_editorServerIpOverride))
            {
                // 에디터 Play에서는 World(NetworkBootstrap)와 같이 이 PC의 캐릭터 서버를 본다.
                config.serverIp = _editorServerIpOverride.Trim();
            }
#endif
            _nextRefresh = 0f;
        }

        private IEnumerator RefreshList()
        {
            CharacterSummary[] list = null;
            yield return CharacterService.Instance.LoadList(result => list = result);
            _listRoutine = null;
            _nextRefresh = Time.unscaledTime + ListRefreshSeconds;

            if (list == null)
            {
                SetStatus(_everLoaded ? $"<color={UiPalette.Hex(UiPalette.Warning)}>캐릭터 서버 연결이 끊겼어요. 다시 연결 중...</color>" : "캐릭터 서버 연결 중...");
                yield break;
            }

            _everLoaded = true;
            var signature = string.Join("|", list.Select(c => $"{c.id}:{c.name}:{c.preview}")); // 미리보기 버전이 바뀌면 새 사진
            if (signature != _listSignature)
            {
                // ID·이름이 그대로면 버튼을 다시 만들지 않는다 (누르는 중인 포인터가 끊기지 않게).
                _listSignature = signature;
                RebuildButtons(list);
            }

            SetStatus(list.Length == 0
                ? $"<color={UiPalette.Hex(UiPalette.Positive)}>● 캐릭터 서버 연결됨</color>  아직 올라온 캐릭터가 없어요"
                : $"<color={UiPalette.Hex(UiPalette.Positive)}>● 캐릭터 서버 연결됨</color>  내 캐릭터를 눌러 주세요");
        }

        private void RebuildButtons(CharacterSummary[] list)
        {
            foreach (var button in _buttons.Values)
            {
                Destroy(button.gameObject);
            }

            _buttons.Clear();
            _names.Clear();
            if (_buttonTemplate == null || _listRoot == null)
            {
                return;
            }

            foreach (var character in list.OrderBy(c => c.id))
            {
                _names[character.id] = character.name;
                var id = character.id;
                var button = Instantiate(_buttonTemplate, _listRoot, false);
                button.name = $"Character_{id}";
                button.gameObject.SetActive(true);
                button.onClick.AddListener(() => Select(id));
                var label = button.GetComponentInChildren<Text>();
                if (label != null)
                {
                    label.text = DisplayName(id);
                }

                AddPreview(button, label, character);
                _buttons[id] = button;
            }

            // 실행 인수 -characterId로 정해진 캐릭터(학생 PC, 지시서 022)가 목록에 있으면 처음 한 번 미리 고른다.
            if (!_preselected && _selected == NetworkPlayer.NoCharacter && _buttons.ContainsKey(LocalPlayerChoice.CharacterId))
            {
                _preselected = true;
                Select(LocalPlayerChoice.CharacterId);
            }

            // 고른 캐릭터가 목록에서 사라졌으면 선택을 푼다.
            if (_selected != NetworkPlayer.NoCharacter && !_buttons.ContainsKey(_selected))
            {
                _selected = NetworkPlayer.NoCharacter;
                _binding?.Load(NetworkPlayer.NoCharacter);
                SetPreviewLabel("캐릭터를 골라 주세요");
            }

            UpdateButtonColors();
            UpdateStartButton();
        }

        private void Select(int id)
        {
            if (_entering)
            {
                return;
            }

            if (_selected == id) return;
            _selected = id;
            SetPreviewLabel($"{DisplayName(id)}\n<size=28>불러오는 중...</size>");
            _binding?.Load(id);
            UpdateButtonColors();
            UpdateStartButton();
            if (_stage != null && _previewCenter != null)
            {
                _stage.Burst(_previewCenter.position);
            }
        }

        private void HandlePreviewApplied(LoadedCharacter character)
        {
            if (this == null)
            {
                return;
            }

            ShowPreview(character != null);
            if (_selected == NetworkPlayer.NoCharacter)
            {
                return;
            }

            SetPreviewLabel(character != null
                ? DisplayName(_selected)
                : $"{DisplayName(_selected)}\n<size=28>모습을 받지 못했어요 (그래도 시작할 수 있어요)</size>");
        }

        private void Enter(int characterId)
        {
            if (_entering)
            {
                return;
            }

            _entering = true;
            LocalPlayerChoice.CharacterId = characterId;
            Debug.Log($"[Title] 시작: 캐릭터 {characterId}, 왼손잡이 {ControlSettings.LeftHanded}, 멀미 방지 {ControlSettings.VignetteName}");
            foreach (var button in GetComponentsInChildren<Button>(true))
            {
                button.interactable = false;
            }

            if (_startLabel != null)
            {
                _startLabel.text = "들어가는 중...";
            }

            StartCoroutine(LoadWorld());
        }

        private IEnumerator LoadWorld()
        {
            if (_stage != null)
            {
                yield return _stage.FadeOut(0.5f);
            }

            yield return SceneManager.LoadSceneAsync(_worldScene);
        }

        private void ShowPreview(bool visible)
        {
            if (_previewAppearance != null)
            {
                _previewAppearance.SetVisualsHidden(!visible);
            }

            if (_previewAnimator != null)
            {
                _previewAnimator.enabled = visible;
            }
        }

        private void UpdateSettingLabels()
        {
            if (_leftHandedLabel != null)
            {
                _leftHandedLabel.text = ControlSettings.LeftHanded ? "왼손잡이: 켜짐" : "왼손잡이: 꺼짐";
            }

            if (_vignetteLabel != null)
            {
                _vignetteLabel.text = $"멀미 방지: {ControlSettings.VignetteName}";
            }
        }

        private void UpdateStartButton()
        {
            if (_startButton != null)
            {
                _startButton.interactable = !_entering && _selected != NetworkPlayer.NoCharacter;
            }

            if (_startLabel != null && !_entering)
            {
                _startLabel.text = _selected != NetworkPlayer.NoCharacter ? "시작!" : "캐릭터를 먼저 골라요";
            }
        }

        private void UpdateButtonColors()
        {
            foreach (var pair in _buttons)
            {
                if (pair.Value.targetGraphic != null)
                {
                    var chosen = pair.Key == _selected;
                    pair.Value.targetGraphic.color = chosen ? SelectedColor : ButtonColor;
                    pair.Value.GetComponentInChildren<Text>().color = chosen ? UiPalette.Accent : UiPalette.Text;
                }
            }
        }

        // 지시서 059: 버튼(320×165) 왼쪽에 앞모습 사진, 오른쪽에 "7번 / 별명". 사진이 없으면 빈 칸.
        private static void AddPreview(Button button, Text label, CharacterSummary character)
        {
            var rect = new GameObject("Preview", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(button.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(126f, 140f); // 사진 244×270과 같은 비율
            rect.anchoredPosition = new Vector2(10f, 0f);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.color = UiPalette.Surface;

            if (label != null)
            {
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(146f, 8f);
                label.rectTransform.offsetMax = new Vector2(-8f, -8f);
                label.text = string.IsNullOrEmpty(character.name) ? $"{character.id}번" : $"{character.id}번\n{character.name}";
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 20;
                label.resizeTextMaxSize = label.fontSize;
            }

            CharacterService.Instance.LoadPreview(character, texture =>
            {
                if (image != null && texture != null)
                {
                    image.texture = texture;
                    image.color = Color.white;
                }
            });
        }

        private string DisplayName(int id) =>
            _names.TryGetValue(id, out var characterName) && !string.IsNullOrEmpty(characterName) ? $"{id}번 {characterName}" : $"{id}번";

        private void SetPreviewLabel(string text)
        {
            if (_previewLabel != null)
            {
                _previewLabel.text = text;
            }
        }

        private void SetStatus(string text)
        {
            if (_statusText != null)
            {
                _statusText.text = text;
            }
        }
    }
}
