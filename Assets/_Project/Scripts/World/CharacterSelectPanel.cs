using JobExperienceWorld.UI;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using JobExperienceWorld.Character;
using JobExperienceWorld.Network;
using JobExperienceWorld.Player;
using JobExperienceWorld.DebugTools;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JobExperienceWorld.World
{
    /// <summary>
    /// 월드 공간 캐릭터 선택 패널 (캐러셀). 가운데에 지금 내 캐릭터를 크게, 양옆에 이전·다음 캐릭터를 작게 보여주고
    /// 양옆 카드를 누르면 그 캐릭터로 바로 바꾼다 (옆 거울에 바로 보인다). 목록은 GET /api/characters를 5초마다 갱신.
    /// VR 입력은 Interaction SDK의 RayCanvas가 담당.
    /// </summary>
    public class CharacterSelectPanel : MonoBehaviour
    {
        [SerializeField] private Button _previousButton;
        [SerializeField] private Button _nextButton;
        [SerializeField] private Text _currentText;
        [Tooltip("가운데 카드 아래 안내 (◀ ▶ 눌러서 바꿔요, 데스크톱은 ← → 키도)")]
        [SerializeField] private Text _hintText;
        [SerializeField] private Button _refreshButton;
        [SerializeField] private Text _statusText;
        [SerializeField] private bool _showDebugGui = true;

        private const float AutoRefreshSeconds = 5f; // 규약: Quest는 5초마다 목록 확인 (다시 보낸 캐릭터 반영)

        private readonly List<int> _ids = new List<int>();
        private readonly Dictionary<int, string> _names = new Dictionary<int, string>();
        private readonly Dictionary<int, CharacterSummary> _summaries = new Dictionary<int, CharacterSummary>();
        // 지시서 059: 이전·지금·다음 카드의 앞모습 사진 (실행 중에 만든다, 씬은 그대로)
        private RawImage _currentImage, _previousImage, _nextImage;
        private readonly Dictionary<RawImage, int> _imageIds = new Dictionary<RawImage, int>();
        private NetworkPlayer _boundPlayer;
        private Coroutine _refreshRoutine;
        private string _listSignature;
        private float _nextAutoRefresh;
        private int _shownId = int.MinValue;
        private string _debugIdInput = "1";

        private void Awake()
        {
            if (_previousButton != null)
            {
                _previousButton.onClick.AddListener(() => Step(-1));
            }

            if (_nextButton != null)
            {
                _nextButton.onClick.AddListener(() => Step(1));
            }

            if (_refreshButton != null)
            {
                _refreshButton.onClick.AddListener(Refresh);
            }

            BuildPreviewImages();
            Render();
            SetStatus("서버 접속 중...");
        }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            if (manager != null && manager.IsServer && !manager.IsClient)
            {
                gameObject.SetActive(false); // 헤드리스 서버에는 패널이 필요 없다.
                return;
            }

            // 접속(또는 재접속)해서 로컬 플레이어가 새로 생기면 목록을 받는다.
            var local = NetworkPlayer.Local;
            if (local != _boundPlayer)
            {
                _boundPlayer = local;
                if (local != null)
                {
                    Refresh();
                }
                else
                {
                    _ids.Clear();
                    _listSignature = null;
                    Render();
                    SetStatus("서버 접속 중...");
                }
            }

            // 다른 곳(타이틀·디버그 창)에서 캐릭터를 바꿔도 가운데 카드를 맞춘다.
            if (CurrentId() != _shownId)
            {
                Render();
            }

            // 데스크톱 테스트: ← → 로 넘긴다 (Quest에는 키보드가 없다)
            var keyboard = Keyboard.current;
            if (keyboard != null && CanSelectDesktop)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame)
                {
                    Step(-1);
                }
                else if (keyboard.rightArrowKey.wasPressedThisFrame)
                {
                    Step(1);
                }
            }

            // 새로 올라온 캐릭터·다시 보낸 캐릭터(버전)를 반영하기 위해 조용히 다시 받는다.
            if (local != null && _refreshRoutine == null && Time.unscaledTime >= _nextAutoRefresh)
            {
                _refreshRoutine = StartCoroutine(RefreshRoutine(false));
            }
        }

        public void Refresh()
        {
            if (_refreshRoutine != null)
            {
                StopCoroutine(_refreshRoutine);
            }

            _refreshRoutine = StartCoroutine(RefreshRoutine(true));
        }

        private IEnumerator RefreshRoutine(bool manual)
        {
            if (manual)
            {
                SetStatus("캐릭터 목록 받는 중...");
                _listSignature = null;
            }

            CharacterSummary[] list = null;
            yield return CharacterService.Instance.LoadList(result => list = result, manual);
            _refreshRoutine = null;
            _nextAutoRefresh = Time.unscaledTime + AutoRefreshSeconds;

            if (list == null)
            {
                if (manual || _ids.Count == 0)
                {
                    SetStatus("목록을 받지 못했습니다. 새로고침을 눌러 주세요.");
                }

                yield break;
            }

            var signature = string.Join("|", list.Select(c => $"{c.id}:{c.name}:{c.preview}")); // 미리보기 버전이 바뀌면 새 사진
            if (signature == _listSignature)
            {
                yield break;
            }

            _listSignature = signature;
            _ids.Clear();
            _names.Clear();
            _summaries.Clear();
            _imageIds.Clear(); // 새 버전 사진으로 다시 받게
            foreach (var character in list.OrderBy(c => c.id))
            {
                _ids.Add(character.id);
                _summaries[character.id] = character;
                if (!string.IsNullOrEmpty(character.name))
                {
                    _names[character.id] = character.name;
                }
            }

            Render();
        }

        // 지금 내 캐릭터. 고른 값(LocalPlayerChoice)은 누르는 즉시 바뀌어 서버 응답을 기다리는 동안 카드가 되돌아가지 않는다.
        private static int CurrentId()
        {
            var local = NetworkPlayer.Local;
            if (local == null)
            {
                return NetworkPlayer.NoCharacter;
            }

            return LocalPlayerChoice.CharacterId > 0 ? LocalPlayerChoice.CharacterId : local.CharacterId;
        }

        // 목록에서 한 칸 넘긴다 (끝에서 처음으로 돌아감). 아직 안 골랐으면 처음(다음) / 마지막(이전)부터.
        // 광장 패널이 여러 개라 키 한 번에 한 패널만 넘긴다 (지시서 027)
        private static bool CanSelectDesktop => NetworkPlayer.Local != null && NetworkPlayer.Local.IsSpawned &&
            NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient &&
            PlayerLocomotion.Local != null && PlayerLocomotion.Local.IsDesktopMode && !DesktopMenu.BlocksInput &&
            WorldZones.Instance != null && WorldZones.Instance.CurrentKind == ZoneKind.Plaza;

        private static CharacterSelectPanel _debugPanel;
        private static int _lastStepFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _debugPanel = null;
            _lastStepFrame = -1;
        }

        private void Step(int direction)
        {
            if (_ids.Count == 0 || _lastStepFrame == Time.frameCount)
            {
                return;
            }

            _lastStepFrame = Time.frameCount;

            var index = _ids.IndexOf(CurrentId());
            var next = index < 0
                ? (direction > 0 ? 0 : _ids.Count - 1)
                : (index + direction + _ids.Count) % _ids.Count;
            Select(_ids[next]);
        }

        private void Select(int id)
        {
            if (NetworkPlayer.Local == null)
            {
                SetStatus("서버에 연결되어 있지 않습니다.");
                return;
            }

            NetworkPlayer.Local.SelectCharacter(id);
            Render();
        }

        private void Render()
        {
            var id = CurrentId();
            _shownId = id;
            var count = _ids.Count;
            var index = _ids.IndexOf(id);

            // 양옆 카드는 캐릭터가 2명 이상일 때만 (1명이면 이미 그 캐릭터이거나 가운데에서 고름)
            var showSides = count >= 2 || (count == 1 && index < 0);
            var previousId = count == 0 ? 0 : _ids[index < 0 ? count - 1 : (index - 1 + count) % count];
            var nextId = count == 0 ? 0 : _ids[index < 0 ? 0 : (index + 1) % count];
            SetSide(_previousButton, showSides, previousId, "◀");
            SetSide(_nextButton, showSides, nextId, "▶");
            ShowPreview(_previousImage, showSides ? previousId : 0);
            ShowPreview(_nextImage, showSides ? nextId : 0);
            ShowPreview(_currentImage, index >= 0 ? id : 0);

            // 가운데: 사진 아래 번호·이름. 아직 안 골랐으면 ? + 지금 이름(플레이어 n)
            if (_currentText != null)
            {
                var local = NetworkPlayer.Local;
                _currentText.text = index >= 0
                    ? $"{id}번 {NameOf(id)}\n<size=30>{index + 1} / {count}</size>"
                    : $"?\n<size=40>{(local != null ? local.DisplayName : "")}</size>";
            }

            if (_hintText != null)
            {
                var keys = Application.platform == RuntimePlatform.Android ? "" : " (PC: ← →)";
                _hintText.text = count == 0 ? ""
                    : index >= 0 ? $"◀ ▶ 눌러서 바꿔요{keys}"
                    : $"◀ ▶ 눌러서 골라요{keys}";
            }

            if (NetworkPlayer.Local == null)
            {
                return;
            }

            if (count == 0)
            {
                SetStatus(_listSignature == null ? "캐릭터 목록 받는 중..." : "아직 업로드된 캐릭터가 없습니다.");
            }
            else
            {
                SetStatus(index >= 0 ? "옆 거울에서 내 모습을 확인해요" : "내 캐릭터를 골라 주세요.");
            }
        }

        private void SetSide(Button button, bool visible, int id, string arrow)
        {
            if (button == null)
            {
                return;
            }

            button.gameObject.SetActive(visible);
            var label = button.GetComponentInChildren<Text>(true);
            if (visible && label != null)
            {
                label.text = $"{arrow} {id}번\n<size=30>{NameOf(id)}</size>";
            }
        }

        // 사진 칸: 가운데 카드는 위쪽 큰 사진, 양옆 카드는 위쪽 작은 사진. 글자는 사진 아래로 내린다.
        private void BuildPreviewImages()
        {
            if (_currentText != null)
            {
                var inner = (RectTransform)_currentText.transform.parent;
                _currentImage = CreatePreviewImage(inner, new Vector2(270f, 300f), -16f);
                var label = _currentText.rectTransform;
                label.offsetMax = new Vector2(label.offsetMax.x, -330f);
                _currentText.fontSize = 56;
                _currentText.resizeTextForBestFit = true;
                _currentText.resizeTextMinSize = 24;
                _currentText.resizeTextMaxSize = 56;
            }

            _previousImage = BuildSideImage(_previousButton);
            _nextImage = BuildSideImage(_nextButton);
        }

        private static RawImage BuildSideImage(Button button)
        {
            if (button == null)
            {
                return null;
            }

            var image = CreatePreviewImage((RectTransform)button.transform, new Vector2(170f, 188f), -14f);
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = new Vector2(8f, 8f);
                label.rectTransform.offsetMax = new Vector2(-8f, -210f);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 20;
                label.resizeTextMaxSize = label.fontSize;
            }

            return image;
        }

        private static RawImage CreatePreviewImage(RectTransform parent, Vector2 size, float top)
        {
            var rect = new GameObject("Preview", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(0f, top);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        // id 0 = 숨김. 사진이 없거나 아직 받는 중이면 빈 회색 칸.
        private void ShowPreview(RawImage image, int id)
        {
            if (image == null || (_imageIds.TryGetValue(image, out var shown) && shown == id))
            {
                return;
            }

            _imageIds[image] = id;
            image.enabled = id > 0;
            image.texture = null;
            image.color = UiPalette.Raised;
            if (id <= 0 || !_summaries.TryGetValue(id, out var summary))
            {
                return;
            }

            CharacterService.Instance.LoadPreview(summary, texture =>
            {
                // 받는 사이 다른 캐릭터로 넘겼으면 버린다
                if (image == null || texture == null || !_imageIds.TryGetValue(image, out var now) || now != id)
                {
                    return;
                }

                image.texture = texture;
                image.color = Color.white;
            });
        }

        private string NameOf(int id) => _names.TryGetValue(id, out var characterName) ? characterName : "";

        private void SetStatus(string message)
        {
            if (_statusText != null)
            {
                _statusText.text = message;
            }
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        // 에디터/시뮬레이터에서 VR 입력 없이 테스트하기 위한 대체 수단.
        private void OnGUI()
        {
            if (!_showDebugGui || !DebugFlags.Enabled || !CanSelectDesktop) return;
            if (_debugPanel == null || !_debugPanel.isActiveAndEnabled) _debugPanel = this;
            if (_debugPanel != this)
            {
                return;
            }

            UiOverlay.Panel(new Rect(4, 40, 420, 28));
            UiOverlay.Label(new Rect(10, 40, 90, 24), "캐릭터 ID");
            _debugIdInput = GUI.TextField(new Rect(100, 40, 60, 24), _debugIdInput);
            if (GUI.Button(new Rect(170, 40, 60, 24), "적용") && int.TryParse(_debugIdInput, out var id))
            {
                Select(id);
            }

            UiOverlay.Label(new Rect(240, 40, 300, 24), $"현재: {NetworkPlayer.Local.CharacterId}");
        }
#endif
    }
}
