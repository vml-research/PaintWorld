using System.Collections.Generic;
using JobExperienceWorld.Character;
using JobExperienceWorld.Network;
using JobExperienceWorld.Server;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace JobExperienceWorld.World
{
    /// <summary>
    /// 로컬 플레이어가 고른 캐릭터를 비춰주는 거울. 내 아바타는 내 눈에 숨겨지므로 자기 캐릭터를 확인하는 용도.
    /// 반사 카메라(화면을 한 번 더 렌더링) 대신, 거울면 뒤의 반전된(scale z = -1) _reflectionRoot 아래의 머리 타깃에
    /// 내 머리 포즈를 그대로 복사하고, 같은 공간의 아바타(AvatarBody)가 그 머리를 따라가는 "가짜 거울"이라
    /// Quest에서 추가 렌더링 비용이 거의 없다.
    /// 이 오브젝트의 위치 = 거울면, forward = 거울을 보는 사람 쪽.
    /// 반사 공간은 MirrorReflection 레이어로 두어, URP Renderer의 RenderObjects 피처가 거울 유리의
    /// 스텐실 영역 안에서만 그린다 (거울 밖 각도에서는 보이지 않음).
    /// </summary>
    [DefaultExecutionOrder(100)] // NetworkPlayer.LateUpdate가 머리를 갱신한 뒤, AvatarBody(150)보다 먼저.
    public class CharacterPreview : MonoBehaviour
    {
        public const string ReflectionLayerName = "MirrorReflection";

        [SerializeField] private CharacterAppearance _appearance;
        [SerializeField] private Text _nameLabel;
        [Tooltip("localScale z = -1 인 반사 공간. 자식 HeadTarget + Avatar가 거울 속 모습")]
        [SerializeField] private Transform _reflectionRoot;
        [Tooltip("거울 속 머리 위치 (반사 공간의 자식, 아바타가 따라감)")]
        [SerializeField] private Transform _head;

        // 관제 화면(화면 있는 서버)에서 관전 중이 아니면 거울 앞 이 거리 안의 가장 가까운 사람을 비춘다
        private const float ServerReflectRange = 6f;

        private CharacterBinding _binding;
        private int _shownId = CharacterBinding.NoCharacter;
        private static readonly List<CharacterPreview> All = new List<CharacterPreview>();
        private static CharacterPreview _selected;
        private static float _nextCheck;
        private Renderer _mask;
        private Renderer _depthClear;
        private Renderer _backdrop;
        private AvatarPoseCopy _poseCopy;
        private NetworkPlayer _target;

        /// <summary>현재 버전 거울(반사 공간 + 아바타)인지. 빌더가 예전 거울을 다시 만들지 판단할 때 쓴다.</summary>
        public bool HasAvatar => _reflectionRoot != null && _reflectionRoot.GetComponentInChildren<AvatarBody>(true) != null;

        private void Awake()
        {
            _binding = new CharacterBinding(_appearance, () => this != null);
            _binding.Applied += HandleApplied;
            _mask = transform.Find("StencilMask")?.GetComponent<Renderer>();
            _depthClear = transform.Find("DepthClear")?.GetComponent<Renderer>();
            _backdrop = transform.Find("Backdrop")?.GetComponent<Renderer>();

            // 거울 아바타는 내 아바타의 팔·다리 자세를 따라 한다 (없으면 T자)
            var mirrorAvatar = _reflectionRoot != null ? _reflectionRoot.GetComponentInChildren<AvatarBody>(true) : null;
            if (mirrorAvatar != null && !mirrorAvatar.TryGetComponent(out _poseCopy))
            {
                _poseCopy = mirrorAvatar.gameObject.AddComponent<AvatarPoseCopy>();
            }
            SetLabel("캐릭터를 골라 주세요");
            SetReflecting(false);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            _selected = null;
            _nextCheck = 0f;
        }

        private void OnEnable()
        {
            All.Add(this);
            All.Sort((left, right) => left.transform.GetSiblingIndex().CompareTo(right.transform.GetSiblingIndex()));
            _nextCheck = 0f;
        }

        private void OnDisable()
        {
            All.Remove(this);
            if (_selected == this)
            {
                SetReflecting(false);
                _selected = null;
            }
            _nextCheck = 0f;
        }

        private void SetReflecting(bool active)
        {
            if (_reflectionRoot != null) _reflectionRoot.gameObject.SetActive(active);
            if (_mask != null) _mask.enabled = active;
            if (_depthClear != null) _depthClear.enabled = active;
            if (_backdrop != null) _backdrop.enabled = !active;
            if (_nameLabel != null) _nameLabel.gameObject.SetActive(active);
            if (!active)
            {
                _target = null;
                SetCharacter(CharacterBinding.NoCharacter);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + 0.25f;
                SelectMirror();
            }

            if (this == _selected && _target != null)
            {
                SetCharacter(_target.CharacterId);
            }
        }

        private void SetCharacter(int id)
        {
            if (id == _shownId) return;
            _shownId = id;
            if (id != CharacterBinding.NoCharacter)
            {
                SetLabel($"{id}번 불러오는 중...");
            }
            _binding.Load(id);
        }

        private void LateUpdate()
        {
            if (this != _selected || _target == null || !_target.IsSpawned) return;
            if (_poseCopy != null) _poseCopy.Source = _target.transform.Find("Avatar");
            Mirror(_target.Head, _head);
        }

        private static void SelectMirror()
        {
            CharacterPreview best = null;
            NetworkPlayer target = null;
            var maxDistanceSquared = 100f;
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null &&
                (WorldZones.Instance == null || WorldZones.Instance.Current == 0))
            {
                var player = NetworkPlayer.Local;
                var nm = NetworkManager.Singleton;
                if (player == null && nm != null && nm.IsServer && !nm.IsClient)
                {
                    var main = Camera.main;
                    if (main != null && main.TryGetComponent<ServerObserverCamera>(out var observer))
                        player = observer.Target;
                    if (player == null)
                    {
                        maxDistanceSquared = ServerReflectRange * ServerReflectRange;
                        foreach (var client in nm.ConnectedClientsList)
                        {
                            if (client.PlayerObject != null && client.PlayerObject.TryGetComponent<NetworkPlayer>(out var candidate))
                                Consider(candidate);
                        }
                    }
                }
                Consider(player);
            }

            if (_selected != best)
            {
                if (_selected != null) _selected.SetReflecting(false);
                _selected = best;
                if (best != null) best.SetReflecting(true);
            }
            if (best != null) best._target = target;

            void Consider(NetworkPlayer candidate)
            {
                if (candidate == null || !candidate.IsSpawned || candidate.Head == null) return;
                foreach (var mirror in All)
                {
                    var offset = candidate.Head.position - mirror.transform.position;
                    var distance = offset.sqrMagnitude;
                    if (Vector3.Dot(offset, mirror.transform.forward) <= 0f || distance > maxDistanceSquared) continue;
                    if (distance == maxDistanceSquared && best != null)
                    {
                        if (best == _selected && target == best._target) continue;
                        if (mirror != _selected && mirror.transform.GetSiblingIndex() >= best.transform.GetSiblingIndex()) continue;
                    }
                    best = mirror;
                    target = candidate;
                    maxDistanceSquared = distance;
                }
            }
        }

        private void OnDestroy()
        {
            _binding?.Dispose();
        }

        // 거울면(이 오브젝트) 기준 좌표를 그대로 반사 공간의 로컬 좌표로 쓰면, z가 뒤집혀 거울 속 위치/자세가 된다.
        private void Mirror(Transform source, Transform target)
        {
            if (source == null || target == null)
            {
                return;
            }

            target.localPosition = transform.InverseTransformPoint(source.position);
            target.localRotation = Quaternion.Inverse(transform.rotation) * source.rotation;
        }

        private void HandleApplied(LoadedCharacter character)
        {
            // 새로 붙은 장식도 거울 안에서만 보이도록 레이어를 맞춘다.
            ApplyReflectionLayer();

            if (character == null)
            {
                SetLabel(_shownId == CharacterBinding.NoCharacter ? "캐릭터를 골라 주세요" : $"{_shownId}번을 불러오지 못했습니다");
                return;
            }

            var characterName = string.IsNullOrEmpty(character.Data.name) ? "" : $" {character.Data.name}";
            SetLabel($"{character.Id}.{characterName}");
        }

        private void ApplyReflectionLayer()
        {
            if (_reflectionRoot == null)
            {
                return;
            }

            var layer = LayerMask.NameToLayer(ReflectionLayerName);
            if (layer < 0)
            {
                Debug.LogWarning($"[CharacterPreview] '{ReflectionLayerName}' 레이어가 없습니다. Tools/Setup/Build World Scene을 다시 실행하세요.");
                return;
            }

            foreach (var t in _reflectionRoot.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
            }
        }

        private void SetLabel(string text)
        {
            if (_nameLabel != null)
            {
                _nameLabel.text = text;
            }
        }
    }
}
