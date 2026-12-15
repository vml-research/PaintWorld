using System.Collections.Generic;
using UnityEngine;
using Wonju.CharacterShared;

namespace JobExperienceWorld.Character
{
    /// <summary>
    /// 다운로드한 캐릭터를 아바타 모델(공유 패키지 com.wonju.character-shared의 Character)에 적용한다:
    /// 텍스처 → 대상 Renderer의 인스턴스 머티리얼, 장식 → 규약 검사(CharacterContract) 후 _boneRoot 아래 같은 이름의 본.
    /// 장식 배치는 페인팅 앱과 같은 CharacterContract.Apply를 써서 두 앱의 해석이 같다.
    /// </summary>
    public class CharacterAppearance : MonoBehaviour
    {
        [Tooltip("공유 패키지의 AccessoryDatabase (Runtime/AccessoryDatabase.asset)")]
        [SerializeField] private AccessoryDatabase _accessoryDatabase;
        [Tooltip("캐릭터 텍스처를 입힐 Renderer (같은 UV 레이아웃)")]
        [SerializeField] private Renderer[] _skinRenderers = System.Array.Empty<Renderer>();
        [Tooltip("장식을 붙일 본을 찾는 루트 (아바타 모델). 비우면 이 오브젝트")]
        [SerializeField] private Transform _boneRoot;

        private readonly List<Material> _instanceMaterials = new List<Material>();
        private readonly List<Material> _originalMaterials = new List<Material>();
        private readonly List<GameObject> _accessories = new List<GameObject>();
        private readonly List<string> _scanItemIds = new List<string>();
        private int _applyGeneration;
        private bool _visualsHidden;
        private static readonly List<Renderer> RendererBuffer = new List<Renderer>();

        private Transform BoneRoot => _boneRoot != null ? _boneRoot : transform;

        /// <summary>로컬 플레이어처럼 자기 눈에 보이지 않아야 할 때 true. 이후 붙는 장식에도 적용된다.</summary>
        public void SetVisualsHidden(bool hidden)
        {
            _visualsHidden = hidden;
            GetComponentsInChildren(true, RendererBuffer); // 손 카메라 셀카가 매 렌더마다 부르므로 할당 없이
            foreach (var r in RendererBuffer)
            {
                r.enabled = !hidden;
            }
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static MaterialPropertyBlock _tintBlock;

        /// <summary>
        /// 몸 색 덧입히기 (지시서 052a 레이스 유령). 공유 셰이더 Wonju/CharacterPaint의 _BaseColor를 MaterialPropertyBlock으로만 바꿔
        /// 머티리얼·텍스처는 그대로다. 흰색이면 원래대로. 머티리얼을 바꿔 끼워도 블록은 남는다.
        /// </summary>
        public void SetTint(Color color)
        {
            _tintBlock ??= new MaterialPropertyBlock();
            foreach (var r in _skinRenderers)
            {
                if (r == null) continue;
                if (color == Color.white)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }

                _tintBlock.Clear();
                _tintBlock.SetColor(BaseColorId, color);
                r.SetPropertyBlock(_tintBlock);
            }
        }

        public void Apply(LoadedCharacter character)
        {
            ApplyTexture(character.Texture);
            // 버전만 바뀐 경우 같은 스캔을 다시 받지 않게, 새 장식이 참조를 잡은 뒤 이전 스캔을 놓는다.
            var oldScans = _scanItemIds.ToArray();
            _scanItemIds.Clear();
            ClearAccessories();
            AttachAccessories(character.Data);
            ReleaseScans(oldScans);
        }

        /// <summary>프리팹 원래 머티리얼로 되돌리고 장식을 제거한다. 텍스처는 CharacterService 소유라 여기서 지우지 않는다.</summary>
        public void ResetToDefault()
        {
            ClearAccessories();
            ApplyBuild(0f);

            if (_instanceMaterials.Count == 0)
            {
                return;
            }

            for (var i = 0; i < _skinRenderers.Length; i++)
            {
                if (_skinRenderers[i] != null)
                {
                    _skinRenderers[i].sharedMaterial = _originalMaterials[i];
                }
            }

            foreach (var material in _instanceMaterials)
            {
                Destroy(material);
            }

            _instanceMaterials.Clear();
            _originalMaterials.Clear();
        }

        private void OnDestroy()
        {
            ResetToDefault();
        }

        private void ApplyTexture(Texture2D texture)
        {
            if (_instanceMaterials.Count == 0)
            {
                foreach (var r in _skinRenderers)
                {
                    _originalMaterials.Add(r != null ? r.sharedMaterial : null);
                    // renderer.material은 이 Renderer 전용 인스턴스를 만든다 → 플레이어끼리 섞이지 않음.
                    _instanceMaterials.Add(r != null ? r.material : null);
                }

                _instanceMaterials.RemoveAll(m => m == null);
            }

            foreach (var material in _instanceMaterials)
            {
                material.mainTexture = texture; // Wonju/CharacterPaint: _BaseMap
                material.color = Color.white;
            }
        }

        // 체형 body.build(-1~1) → 공유 메시 블렌드셰이프 Slim·Chubby. 관절은 그대로라 AvatarBody·히트박스는 영향 없음.
        private void ApplyBuild(float build)
        {
            foreach (var r in _skinRenderers)
            {
                if (r is SkinnedMeshRenderer skinned)
                {
                    CharacterBody.Apply(skinned, build);
                }
            }
        }

        private void AttachAccessories(CharacterData data)
        {
            if (_accessoryDatabase == null)
            {
                Debug.LogWarning("[CharacterAppearance] AccessoryDatabase가 연결되지 않아 장식을 건너뜀");
                return;
            }

            // 규약 순서대로 잘못된 항목 제거 → 스캔 2개 → 전체 5개 (Contract/CONTRACT.md)
            var issues = new List<CharacterContract.Issue>();
            var sanitized = _accessoryDatabase.Sanitize(data, issues);
            foreach (var issue in issues)
            {
                Debug.LogWarning($"[CharacterAppearance] 캐릭터 {data.id}: {issue}");
            }

            ApplyBuild(sanitized.body != null ? sanitized.body.build : 0f);

            foreach (var entry in sanitized.accessories)
            {
                var bone = CharacterContract.FindBone(BoneRoot, entry.bone);
                if (bone == null)
                {
                    Debug.LogWarning($"[CharacterAppearance] 캐릭터 {data.id}: '{entry.itemId}' @ '{entry.bone}'를 찾지 못해 건너뜀");
                    continue;
                }

                if (entry.IsScan)
                {
                    var generation = _applyGeneration;
                    var service = CharacterService.Instance;
                    service.AcquireScan(entry.itemId, entry.file, result =>
                    {
                        if (this == null || generation != _applyGeneration || bone == null)
                        {
                            if (service != null)
                            {
                                service.ReleaseScan(entry.itemId);
                            }

                            return;
                        }

                        if (result == null)
                        {
                            return;
                        }

                        var scan = Instantiate(result.Template);
                        scan.SetActive(true);
                        AttachAccessory(entry, bone, scan);
                        _scanItemIds.Add(entry.itemId);
                    });
                    continue;
                }

                var definition = _accessoryDatabase.Find(entry.itemId);
                if (definition?.prefab == null)
                {
                    Debug.LogWarning($"[CharacterAppearance] 캐릭터 {data.id}: '{entry.itemId}' @ '{entry.bone}'를 찾지 못해 건너뜀");
                    continue;
                }

                AttachAccessory(entry, bone, Instantiate(definition.prefab));
            }
        }

        private void AttachAccessory(AccessoryEntry entry, Transform bone, GameObject instance)
        {
            instance.name = entry.itemId;
            CharacterContract.Apply(entry, bone, instance.transform);
            SetLayerRecursively(instance, bone.gameObject.layer);

            // 장식이 잡기/물리 인터랙션을 방해하지 않게 한다.
            foreach (var c in instance.GetComponentsInChildren<Collider>(true))
            {
                Destroy(c);
            }

            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = !_visualsHidden;
            }

            _accessories.Add(instance);
        }

        private void ClearAccessories()
        {
            _applyGeneration++;
            foreach (var go in _accessories)
            {
                if (go != null)
                {
                    Destroy(go);
                }
            }

            _accessories.Clear();
            ReleaseScans(_scanItemIds);
            _scanItemIds.Clear();
        }

        private static void ReleaseScans(IEnumerable<string> itemIds)
        {
            var service = CharacterService.Existing;
            if (service == null)
            {
                return;
            }

            foreach (var itemId in itemIds)
            {
                service.ReleaseScan(itemId);
            }
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
            }
        }
    }
}
