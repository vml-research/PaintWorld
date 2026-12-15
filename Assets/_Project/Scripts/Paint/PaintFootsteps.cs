using System.Collections.Generic;
using JobExperienceWorld.Network;
using UnityEngine;

namespace JobExperienceWorld.Paint
{
    /// <summary>
    /// 아레나 안 발걸음 효과 (화면이 있는 기기에서만, 네트워크 추가 없음 — 발 위치는 이미 동기화된 NetworkPlayer.Feet):
    ///   - 물결: 물감 위를 걸으면 발 주변에 동심원 물결 (전역 셰이더 배열 _PaintRipples → PaintLayerOverlay)
    ///   - 발자국: 물감을 밟으면 그 색이 신발에 묻어(TurfManager.ColorAt), 이후 WetSteps걸음 동안 점점 옅어지는 발자국을 남긴다.
    ///     발자국은 10초 뒤 사라지는 표시용이라 점수(%)에는 들어가지 않는다.
    /// 실제 유체 시뮬레이션 대신 셰이더로 흉내 낸다 (Quest 성능).
    /// </summary>
    [RequireComponent(typeof(PaintArena))]
    public class PaintFootsteps : MonoBehaviour
    {
        [Tooltip("발자국 (JobExperience/PaintFootprint)")]
        [SerializeField] private Material _footprintMaterial;
        [SerializeField] private int _maxFootprints = 160;

        private const int MaxRipples = 16;      // PaintLayerOverlay.shader의 MAX_RIPPLES와 같아야 한다
        private const float StepDistance = 0.35f;
        private const int WetSteps = 6;
        private const float FootprintLifetime = 10f;
        private const float FootOffset = 0.09f;  // 몸 중심에서 발까지 (아바타 크기 1 기준)
        private const float FootLength = 0.26f;
        private const float FootWidth = 0.12f;

        private static readonly int RipplesId = Shader.PropertyToID("_PaintRipples");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private static readonly int BirthTimeId = Shader.PropertyToID("_BirthTime");
        private static readonly int MirrorId = Shader.PropertyToID("_Mirror");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");

        private class Walker
        {
            public Vector3 LastStep;
            public bool LeftNext;
            public int WetColor = -1;
            public int WetLeft;
            public Transform Avatar;
        }

        private class Footprint
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public float BirthTime;
        }

        private readonly Vector4[] _ripples = new Vector4[MaxRipples];
        private readonly Dictionary<NetworkPlayer, Walker> _walkers = new Dictionary<NetworkPlayer, Walker>();
        private readonly List<Footprint> _footprints = new List<Footprint>();
        private Material[] _colorMaterials;
        private MaterialPropertyBlock _block;
        private Mesh _quad;
        private PaintArena _arena;
        private int _nextRipple;
        private int _nextFootprint;

        private void Awake()
        {
            _arena = GetComponent<PaintArena>();
            Shader.SetGlobalVectorArray(RipplesId, _ripples); // 배열 크기를 처음에 정해 둔다
            _block = new MaterialPropertyBlock();
            _quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (_footprintMaterial != null)
            {
                _colorMaterials = new Material[PaintPalette.Colors.Length];
                for (var i = 0; i < _colorMaterials.Length; i++)
                {
                    _colorMaterials[i] = new Material(_footprintMaterial) { name = $"Footprint_{i}" };
                    _colorMaterials[i].SetColor(BaseColorId, PaintPalette.Colors[i]);
                }
            }
        }

        internal void ClearPaint()
        {
            _walkers.Clear();
            foreach (var footprint in _footprints)
                if (footprint.Go != null) footprint.Go.SetActive(false);
        }

        private void Update()
        {
            var ripplesChanged = false;
            foreach (var gun in PlayerPaintGun.All)
            {
                var player = gun.NetPlayer;
                if (player == null || player.Feet == null)
                {
                    continue;
                }

                var feet = player.Feet.position;
                if (!_arena.Contains(feet))
                {
                    _walkers.Remove(player);
                    continue;
                }

                if (!_walkers.TryGetValue(player, out var walker))
                {
                    _walkers[player] = new Walker { LastStep = feet, Avatar = player.transform.Find("Avatar") };
                    continue;
                }

                var moved = feet - walker.LastStep;
                moved.y = 0f;
                if (moved.sqrMagnitude < StepDistance * StepDistance)
                {
                    continue;
                }

                // 순간이동·높이 변화가 큰 이동(점프대·부활)은 발걸음이 아니다
                var teleported = moved.sqrMagnitude > 4f || Mathf.Abs(feet.y - walker.LastStep.y) > 0.5f;
                walker.LastStep = feet;
                if (teleported)
                {
                    continue;
                }

                ripplesChanged |= Step(walker, feet, Facing(walker, moved.normalized));
            }

            if (ripplesChanged)
            {
                Shader.SetGlobalVectorArray(RipplesId, _ripples);
            }

            RetireFootprints();
        }

        // 캐릭터가 바라보는 방향 (아바타 몸 = AvatarBody가 머리 좌우 방향으로 돌림). 옆걸음·뒷걸음에도 발자국은 몸 방향을 향한다.
        private static Vector3 Facing(Walker walker, Vector3 fallback)
        {
            if (walker.Avatar == null)
            {
                return fallback;
            }

            var forward = walker.Avatar.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.01f ? forward.normalized : fallback;
        }

        // 한 걸음: 왼발·오른발 번갈아 발 아래 바닥을 찾아 물결·신발 물감·발자국 처리. 물결을 바꿨으면 true.
        /// <param name="direction">캐릭터가 바라보는 방향 (발 좌우 위치·발자국 방향 기준)</param>
        private bool Step(Walker walker, Vector3 feet, Vector3 direction)
        {
            var scale = walker.Avatar != null ? walker.Avatar.lossyScale.y : 1f;
            var side = Vector3.Cross(Vector3.up, direction) * (walker.LeftNext ? -1f : 1f);
            var foot = feet + side * (FootOffset * scale);
            var mirror = walker.LeftNext;
            walker.LeftNext = !walker.LeftNext;

            if (!Physics.Raycast(foot + Vector3.up * 0.5f, Vector3.down, out var hit, 1.2f, PaintBallistics.WorldMask, QueryTriggerInteraction.Ignore) ||
                hit.normal.y < 0.7f || !hit.collider.TryGetComponent<PaintableSurface>(out _))
            {
                return false;
            }

            _ripples[_nextRipple] = new Vector4(hit.point.x, hit.point.y, hit.point.z, Time.timeSinceLevelLoad);
            _nextRipple = (_nextRipple + 1) % MaxRipples;

            var turf = TurfManager.Instance;
            var under = turf != null ? turf.ColorAt(hit.point) : -1;
            if (under >= 0)
            {
                // 물감을 밟았다 → 신발에 그 색이 묻는다 (물감 위 발자국은 같은 색이라 안 보이므로 찍지 않음)
                walker.WetColor = under;
                walker.WetLeft = WetSteps;
            }
            else if (walker.WetLeft > 0 && walker.WetColor >= 0)
            {
                // 처음 몇 걸음은 진하게, 마지막에 빠르게 옅어짐
                var strength = Mathf.Pow(walker.WetLeft / (float)WetSteps, 0.6f);
                PlaceFootprint(hit.point, hit.normal, direction, walker.WetColor, strength, mirror, scale);
                walker.WetLeft--;
            }

            return true;
        }

        private void PlaceFootprint(Vector3 point, Vector3 normal, Vector3 direction, int color, float strength, bool mirror, float scale)
        {
            if (_colorMaterials == null || color >= _colorMaterials.Length)
            {
                return;
            }

            Footprint footprint;
            if (_footprints.Count < _maxFootprints)
            {
                var go = new GameObject("Footprint");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _quad;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                footprint = new Footprint { Go = go, Renderer = renderer };
                _footprints.Add(footprint);
            }
            else
            {
                footprint = _footprints[_nextFootprint]; // 가장 오래된 것을 다시 쓴다
                _nextFootprint = (_nextFootprint + 1) % _footprints.Count;
            }

            // 판은 바닥에 눕히고(앞면 = 바닥 법선) 판의 위쪽(y)을 걷는 방향으로
            var forward = Vector3.ProjectOnPlane(direction, normal).normalized;
            footprint.Go.transform.SetPositionAndRotation(point + normal * 0.004f, Quaternion.LookRotation(-normal, forward));
            footprint.Go.transform.localScale = new Vector3(FootWidth * scale, FootLength * scale, 1f);
            footprint.Renderer.sharedMaterial = _colorMaterials[color];
            footprint.BirthTime = Time.time;

            _block.Clear();
            _block.SetFloat(StrengthId, strength);
            _block.SetFloat(BirthTimeId, Time.timeSinceLevelLoad);
            _block.SetFloat(MirrorId, mirror ? 1f : 0f);
            _block.SetFloat(SeedId, Random.Range(0f, 100f));
            footprint.Renderer.SetPropertyBlock(_block);
            footprint.Go.SetActive(true);
        }

        // 다 사라진 발자국은 꺼 둔다 (그리기 비용 0)
        private void RetireFootprints()
        {
            foreach (var footprint in _footprints)
            {
                if (footprint.Go.activeSelf && Time.time - footprint.BirthTime > FootprintLifetime)
                {
                    footprint.Go.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            System.Array.Clear(_ripples, 0, _ripples.Length);
            Shader.SetGlobalVectorArray(RipplesId, _ripples);
            if (_colorMaterials == null)
            {
                return;
            }

            foreach (var material in _colorMaterials)
            {
                if (material != null)
                {
                    Destroy(material);
                }
            }
        }
    }
}
