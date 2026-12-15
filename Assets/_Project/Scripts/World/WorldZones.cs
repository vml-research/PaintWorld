using System;
using System.Collections;
using System.Collections.Generic;
using JobExperienceWorld.Paint;
using JobExperienceWorld.Player;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JobExperienceWorld.World
{
    /// <summary>구역 종류 (지시서 024). 구역 번호 대신 이것으로 판단한다. 값은 메시지(JE.ToZone)로도 보내므로 순서를 바꾸지 않는다.</summary>
    public enum ZoneKind : byte
    {
        Plaza = 0,
        Arena = 1,
        Race = 2,
        Maze = 3, // 지시서 025
    }

    /// <summary>
    /// 구역별 렌더 (광장 / 물감총 경기장 방 / 장애물 레이스 방). 각 기기가 내 위치로 지금 구역을 정하고, 다른 구역은 그리지 않는다.
    /// - 끄는 것: Renderer.forceRenderingOff, Terrain.enabled(그리기만, TerrainCollider는 남음), Canvas.enabled(내가 끈 것만 다시 켬).
    /// - 충돌체·GameObject는 건드리지 않는다: 에디터 Host는 서버 판정(바닥·물감 공)도 돌리므로 다른 구역 사람의 판정이 깨지면 안 된다.
    /// - 다른 플레이어도 발이 내 구역 밖이면 그 사람 아래 렌더러·캔버스를 끈다 (장식이 늦게 붙으므로 검사 때마다 다시).
    /// - 화면 없는 서버(헤드리스)에서는 꺼진다. 포털 이동 때 쓰는 눈앞 검은 판(페이드)도 여기 있다.
    /// </summary>
    public class WorldZones : MonoBehaviour
    {
        [Serializable]
        public class Zone
        {
            public string Name;
            public ZoneKind Kind;
            [Tooltip("이 구역으로 보는 범위 (월드 좌표). 첫 구역은 기본값이라 범위를 보지 않는다")]
            public Bounds Area;
            [Tooltip("이 구역에서만 그리는 오브젝트 루트들")]
            public Transform[] Roots = Array.Empty<Transform>();
            [Tooltip("물감 자국·공처럼 실행 중에 렌더러가 생기면 꺼져 있는 동안 1초마다 다시 끈다")]
            public bool Dynamic;
        }

        [SerializeField] private Zone[] _zones = Array.Empty<Zone>();
        [Tooltip("눈앞을 덮는 검은 판 (Title_Fade 머티리얼, 처음엔 꺼짐)")]
        [SerializeField] private Renderer _fadeQuad;

        private const float CheckInterval = 0.25f;
        private const float DynamicInterval = 1f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static WorldZones Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        /// <summary>지금 내가 있는 구역 번호 (0 = 광장)</summary>
        public int Current => _current;

        private int _current = -1;
        private float _nextCheck, _nextDynamic;
        private Material _fadeMaterial;
        private readonly List<Renderer> _renderers = new List<Renderer>();
        private readonly List<Terrain> _terrains = new List<Terrain>();
        private readonly List<Canvas> _canvases = new List<Canvas>();
        // 내가 끈 캔버스·Terrain만 다시 켠다 (원래 꺼져 있던 것은 그대로)
        private readonly Dictionary<object, HashSet<Behaviour>> _disabled = new Dictionary<object, HashSet<Behaviour>>();
        private readonly HashSet<GameObject> _hiddenPlayers = new HashSet<GameObject>();
        private readonly List<GameObject> _stalePlayers = new List<GameObject>();

        /// <summary>위치가 속한 구역. 뒤 구역부터 범위를 보고, 아무 데도 아니면 0 (광장).</summary>
        public static int ZoneAt(IReadOnlyList<Zone> zones, Vector3 position)
        {
            for (var i = zones.Count - 1; i >= 1; i--)
            {
                if (zones[i].Area.Contains(position))
                {
                    return i;
                }
            }

            return 0;
        }

        public int ZoneAt(Vector3 position) => ZoneAt(_zones, position);

        public IReadOnlyList<Zone> Zones => _zones;

        /// <summary>위치가 속한 구역 종류</summary>
        public ZoneKind KindAt(Vector3 position) => _zones.Length == 0 ? ZoneKind.Plaza : _zones[ZoneAt(position)].Kind;

        /// <summary>지금 내가 있는 구역 종류</summary>
        public ZoneKind CurrentKind => _current >= 0 && _current < _zones.Length ? _zones[_current].Kind : ZoneKind.Plaza;

        /// <summary>관제·관전 화면에 쓰는 짧은 이름</summary>
        public static string Label(ZoneKind kind) => kind switch
        {
            ZoneKind.Arena => "경기장",
            ZoneKind.Race => "레이스",
            ZoneKind.Maze => "미로",
            _ => "광장",
        };

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                enabled = false;
                return;
            }

            Instance = this;
            if (_fadeQuad != null)
            {
                _fadeQuad.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            // 에디터에서 끄거나 씬을 닫을 때 숨긴 것을 되돌린다
            if (_current >= 0)
            {
                for (var i = 0; i < _zones.Length; i++)
                {
                    SetZoneVisible(i, true);
                }

                _current = -1;
            }

            foreach (var player in _hiddenPlayers)
            {
                if (player != null)
                {
                    SetPlayerVisible(player, true);
                }
            }

            _hiddenPlayers.Clear();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_fadeMaterial != null)
            {
                Destroy(_fadeMaterial);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCheck || _zones.Length == 0)
            {
                return;
            }

            _nextCheck = Time.unscaledTime + CheckInterval;
            Refresh();
        }

        /// <summary>지금 위치로 구역을 다시 정한다 (포털 순간이동 직후 바로 부른다).</summary>
        public void Refresh()
        {
            if (!enabled || _zones.Length == 0)
            {
                return;
            }

            var zone = ZoneAt(MyPosition());
            if (zone != _current)
            {
                var first = _current < 0;
                _current = zone;
                for (var i = 0; i < _zones.Length; i++)
                {
                    // 처음에는 보이는 상태라 숨길 구역만 처리한다
                    if (i != zone || !first)
                    {
                        SetZoneVisible(i, i == zone);
                    }
                }

                Debug.Log($"[WorldZones] 구역: {_zones[zone].Name}");
                _nextDynamic = Time.unscaledTime + DynamicInterval;
            }
            else if (Time.unscaledTime >= _nextDynamic)
            {
                _nextDynamic = Time.unscaledTime + DynamicInterval;
                for (var i = 0; i < _zones.Length; i++)
                {
                    if (i != _current && _zones[i].Dynamic)
                    {
                        SetZoneVisible(i, false);
                    }
                }
            }

            RefreshPlayers();
        }

        private static Vector3 MyPosition()
        {
            if (PlayerLocomotion.Local != null)
            {
                return PlayerLocomotion.Local.transform.position;
            }

            var camera = Camera.main;
            return camera != null ? camera.transform.position : Vector3.zero;
        }

        private void SetZoneVisible(int index, bool visible)
        {
            foreach (var root in _zones[index].Roots)
            {
                if (root != null)
                {
                    SetTreeVisible(root.gameObject, index, visible);
                }
            }
        }

        private void RefreshPlayers()
        {
            foreach (var gun in PlayerPaintGun.All)
            {
                if (gun == null || gun.IsOwner || gun.NetPlayer == null || gun.NetPlayer.Feet == null)
                {
                    continue;
                }

                var player = gun.NetPlayer.gameObject;
                var hidden = ZoneAt(gun.NetPlayer.Feet.position) != _current;
                if (hidden)
                {
                    _hiddenPlayers.Add(player);
                    SetPlayerVisible(player, false);
                }
                else if (_hiddenPlayers.Remove(player))
                {
                    SetPlayerVisible(player, true);
                }
            }

            // 나간 플레이어 정리
            _stalePlayers.Clear();
            foreach (var player in _hiddenPlayers)
            {
                if (player == null)
                {
                    _stalePlayers.Add(player);
                }
            }

            foreach (var player in _stalePlayers)
            {
                _hiddenPlayers.Remove(player);
            }

            if (_stalePlayers.Count > 0)
            {
                PruneDisabledKeys();
            }
        }

        private void SetPlayerVisible(GameObject player, bool visible) => SetTreeVisible(player, player, visible);

        private void SetTreeVisible(GameObject root, object key, bool visible)
        {
            root.GetComponentsInChildren(true, _renderers);
            foreach (var r in _renderers)
            {
                r.forceRenderingOff = !visible;
            }

            if (!_disabled.TryGetValue(key, out var disabled))
            {
                disabled = new HashSet<Behaviour>();
                _disabled[key] = disabled;
            }

            if (visible)
            {
                foreach (var behaviour in disabled)
                {
                    if (behaviour != null)
                    {
                        behaviour.enabled = true;
                    }
                }

                disabled.Clear();
                return;
            }

            root.GetComponentsInChildren(true, _terrains);
            foreach (var terrain in _terrains)
            {
                if (terrain.enabled)
                {
                    terrain.enabled = false;
                    disabled.Add(terrain);
                }
            }

            root.GetComponentsInChildren(true, _canvases);
            foreach (var canvas in _canvases)
            {
                if (canvas.enabled)
                {
                    canvas.enabled = false;
                    disabled.Add(canvas);
                }
            }
        }

        private void PruneDisabledKeys()
        {
            var dead = new List<object>();
            foreach (var key in _disabled.Keys)
            {
                if (key is Object unityObject && unityObject == null)
                {
                    dead.Add(key);
                }
            }

            foreach (var key in dead)
            {
                _disabled.Remove(key);
            }
        }

        // ───────────── 화면 페이드 (포털) ─────────────

        internal uint FadeVersion { get; private set; }
        internal bool FadeVisible => _fadeQuad != null && _fadeQuad.gameObject.activeSelf;

        /// <summary>눈앞 검은 판의 불투명도를 seconds 동안 alpha로 바꾼다.</summary>
        public IEnumerator FadeTo(float alpha, float seconds)
        {
            return RunFade(alpha, seconds, ++FadeVersion);
        }

        private IEnumerator RunFade(float alpha, float seconds, uint version)
        {
            if (_fadeQuad == null || version != FadeVersion)
            {
                yield break;
            }

            if (_fadeMaterial == null)
            {
                _fadeMaterial = _fadeQuad.material; // 인스턴스 (OnDestroy에서 정리)
                SetAlpha(0f);
            }

            _fadeQuad.gameObject.SetActive(true);
            var start = _fadeMaterial.GetColor(BaseColorId).a;
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (version != FadeVersion) yield break;
                SetAlpha(Mathf.Lerp(start, alpha, t / seconds));
                yield return null;
            }

            if (version != FadeVersion) yield break;
            SetAlpha(alpha);
            if (alpha <= 0f)
            {
                _fadeQuad.gameObject.SetActive(false);
            }
        }

        /// <summary>페이드 판 색 (알파는 그대로). 미로에서 잡히면 붉게, 끝나면 검게 되돌린다.</summary>
        public void SetFadeColor(Color color)
        {
            if (_fadeQuad == null)
            {
                return;
            }

            if (_fadeMaterial == null)
            {
                _fadeMaterial = _fadeQuad.material;
                SetAlpha(0f);
            }

            color.a = _fadeMaterial.GetColor(BaseColorId).a;
            _fadeMaterial.SetColor(BaseColorId, color);
        }

        private void SetAlpha(float alpha)
        {
            var color = _fadeMaterial.GetColor(BaseColorId);
            color.a = alpha;
            _fadeMaterial.SetColor(BaseColorId, color);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            for (var i = 1; i < _zones.Length; i++)
            {
                Gizmos.DrawWireCube(_zones[i].Area.center, _zones[i].Area.size);
            }
        }
    }
}
