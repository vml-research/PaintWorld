using System;
using System.Collections;
using System.Collections.Generic;
using JobExperienceWorld.Config;
using UnityEngine;
using UnityEngine.Networking;
using Wonju.CharacterShared;

namespace JobExperienceWorld.Character
{
    /// <summary>캐릭터 1명의 다운로드 결과. 텍스처는 같은 ID·버전을 쓰는 플레이어끼리 공유한다.</summary>
    public class LoadedCharacter
    {
        public int Id { get; }
        public int Version { get; }
        public CharacterData Data { get; }
        public Texture2D Texture { get; }

        public LoadedCharacter(int id, int version, CharacterData data, Texture2D texture)
        {
            Id = id;
            Version = version;
            Data = data;
            Texture = texture;
        }
    }

    /// <summary>GET /api/characters 목록의 한 항목. 같은 ID를 다시 보내면 version이 오른다.</summary>
    [Serializable]
    public class CharacterSummary
    {
        public int id;
        public string name;
        public int version;
        /// <summary>앞모습 미리보기 경로 (/characters/{id}/preview.png?v=N). 없으면 비어 있음 (지시서 059).</summary>
        public string preview;
    }

    /// <summary>
    /// 캐릭터 서버(페인팅 팀 서버, 3D_Paninting/Server) HTTP 클라이언트. 같은 ID·버전은 캐시해서 재다운로드하지 않고,
    /// 텍스처는 참조 카운트로 관리해 마지막 사용자가 Release하면 Destroy한다.
    /// 목록에서 더 높은 버전을 보면 CharacterUpdated를 알려, 쓰는 쪽이 새 버전으로 다시 받게 한다.
    /// </summary>
    public class CharacterService : MonoBehaviour
    {
        private const int MaxAttempts = 3;
        private const float FirstRetryDelaySeconds = 1f;
        private const int TimeoutSeconds = 10;

        private class Entry
        {
            public LoadedCharacter Character;
            public int Version;
            public int RefCount;
            public bool IsLoading;
            public readonly List<Action<LoadedCharacter>> Waiters = new List<Action<LoadedCharacter>>();
        }

        private class ScanEntry
        {
            public GlbLoader.Result Result;
            public int RefCount;
            public bool IsLoading;
            public bool Failed;
            public readonly List<Action<GlbLoader.Result>> Waiters = new List<Action<GlbLoader.Result>>();
        }

        [Serializable]
        private class CharacterList
        {
            public CharacterSummary[] characters;
        }

        private static CharacterService _instance;

        // 이 프로젝트는 Play 진입 시 도메인 리로드가 꺼져 있어(Enter Play Mode Options) 정적 값이 이전 Play에서 남는다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>(); // ID별 최신 항목
        private readonly Dictionary<LoadedCharacter, Entry> _loaded = new Dictionary<LoadedCharacter, Entry>(); // 구버전 포함
        private readonly Dictionary<int, int> _knownVersions = new Dictionary<int, int>();
        private readonly Dictionary<string, ScanEntry> _scans = new Dictionary<string, ScanEntry>();
        [SerializeField] private Shader _scanShader;

        /// <summary>이미 받아 둔 캐릭터가 서버에서 새 버전으로 바뀌었다 (인자: ID).</summary>
        public event Action<int> CharacterUpdated;
        // 성공한 목록에 포함된 ID와 수동 갱신 여부. 실패한 바인딩만 재시도한다.
        internal event Action<int, bool> CharacterListed;

        /// <summary>이미 만들어진 인스턴스 (없거나 파괴됐으면 null). 해제 경로에서 종료 중 새로 만들지 않도록 쓴다.</summary>
        public static CharacterService Existing => _instance != null ? _instance : null;

        public static CharacterService Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject(nameof(CharacterService));
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<CharacterService>();
                }

                return _instance;
            }
        }

        // 광장 패널 5개·전시관·타이틀이 함께 부르므로 짧게 캐시하고 받는 중인 요청은 같이 기다린다 (지시서 027)
        private const float ListCacheSeconds = 4f;
        private CharacterSummary[] _cachedList;
        private float _cachedListTime = float.NegativeInfinity;
        private List<Action<CharacterSummary[]>> _listWaiters;

        /// <summary>서버의 캐릭터 목록. 버전 변화도 여기서 반영한다. 실패 시 null. 4초 안에 받은 목록은 다시 쓴다.</summary>
        public IEnumerator LoadList(Action<CharacterSummary[]> onDone, bool manual = false)
        {
            if (_cachedList != null && Time.unscaledTime - _cachedListTime < ListCacheSeconds)
            {
                if (manual) NotifyListed(_cachedList, true);
                onDone(_cachedList);
                yield break;
            }

            var done = false;
            CharacterSummary[] result = null;
            if (_listWaiters == null)
            {
                _listWaiters = new List<Action<CharacterSummary[]>>();
                StartCoroutine(FetchList()); // 이 서비스에서 돌려야 부른 쪽이 코루틴을 멈춰도 대기자가 남지 않는다
            }

            _listWaiters.Add(list =>
            {
                result = list;
                done = true;
            });
            while (!done)
            {
                yield return null;
            }

            if (manual && result != null) NotifyListed(result, true);
            onDone(result);
        }

        private void NotifyListed(CharacterSummary[] list, bool manual)
        {
            foreach (var item in list)
            {
                CharacterListed?.Invoke(item.id, manual);
            }
        }

        private IEnumerator FetchList()
        {
            string text = null;
            yield return GetText("/api/characters", t => text = t);

            CharacterSummary[] list = null;
            if (text != null)
            {
                try
                {
                    list = JsonUtility.FromJson<CharacterList>(text)?.characters ?? Array.Empty<CharacterSummary>();
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[CharacterService] 목록 파싱 실패: {e.Message}");
                }
            }

            if (list != null)
            {
                list = Array.FindAll(list, item => item != null && item.id > 0);
                UpdateVersions(list);
                NotifyListed(list, false);
                _cachedList = list;
                _cachedListTime = Time.unscaledTime;
            }

            var waiters = _listWaiters;
            _listWaiters = null;
            foreach (var waiter in waiters)
            {
                waiter(list);
            }
        }

        /// <summary>
        /// 캐릭터(JSON + 텍스처)를 받아 참조 카운트를 1 올린다. 실패 시 null을 넘기며 카운트는 오르지 않는다.
        /// 성공했으면 사용이 끝난 뒤 반드시 Release(받은 객체)를 호출한다.
        /// </summary>
        public void Acquire(int id, Action<LoadedCharacter> onDone)
        {
            if (!_entries.TryGetValue(id, out var entry))
            {
                entry = new Entry { Version = _knownVersions.TryGetValue(id, out var v) ? v : 0 };
                _entries[id] = entry;
            }

            if (entry.Character != null)
            {
                entry.RefCount++;
                onDone(entry.Character);
                return;
            }

            entry.Waiters.Add(onDone);
            if (!entry.IsLoading)
            {
                entry.IsLoading = true;
                StartCoroutine(LoadCharacter(id, entry));
            }
        }

        public void Release(LoadedCharacter character)
        {
            if (character == null || !_loaded.TryGetValue(character, out var entry))
            {
                return;
            }

            entry.RefCount--;
            if (entry.RefCount > 0)
            {
                return;
            }

            Destroy(character.Texture);
            _loaded.Remove(character);
            if (_entries.TryGetValue(character.Id, out var current) && current == entry)
            {
                _entries.Remove(character.Id);
            }
        }

        /// <summary>같은 스캔의 템플릿을 공유한다. 성공 시 사용이 끝나면 ReleaseScan을 호출한다.</summary>
        public void AcquireScan(string itemId, string file, Action<GlbLoader.Result> onDone)
        {
            if (!_scans.TryGetValue(itemId, out var entry))
            {
                entry = new ScanEntry();
                _scans[itemId] = entry;
            }

            if (entry.Failed)
            {
                onDone(null);
                return;
            }

            if (entry.Result != null)
            {
                entry.RefCount++;
                onDone(entry.Result);
                return;
            }

            entry.Waiters.Add(onDone);
            if (!entry.IsLoading)
            {
                entry.IsLoading = true;
                StartCoroutine(LoadScan(itemId, file, entry));
            }
        }

        public void ReleaseScan(string itemId)
        {
            if (!_scans.TryGetValue(itemId, out var entry) || entry.Result == null)
            {
                return;
            }

            entry.RefCount--;
            if (entry.RefCount > 0)
            {
                return;
            }

            entry.Result.Dispose();
            _scans.Remove(itemId);
        }

        // ───── 미리보기 사진 (지시서 059): id마다 최신 버전 1장, 작아서(약 260 KB) 앱이 끝날 때까지 둔다 ─────
        private class PreviewEntry
        {
            public string Path;
            public Texture2D Texture;
            public bool IsLoading;
            public readonly List<Action<Texture2D>> Waiters = new List<Action<Texture2D>>();
        }

        private readonly Dictionary<int, PreviewEntry> _previews = new Dictionary<int, PreviewEntry>();

        /// <summary>
        /// 캐릭터 앞모습 사진. 없거나 실패하면 null. 받은 텍스처는 서비스가 갖고 있으니 Destroy하지 않는다
        /// (새 버전 사진을 받으면 예전 것은 서비스가 지움 → 쓰는 쪽은 목록이 바뀌면 다시 요청).
        /// </summary>
        public void LoadPreview(CharacterSummary summary, Action<Texture2D> onDone)
        {
            if (summary == null || string.IsNullOrEmpty(summary.preview))
            {
                onDone(null);
                return;
            }

            if (!_previews.TryGetValue(summary.id, out var entry) || entry.Path != summary.preview)
            {
                if (entry != null)
                {
                    DiscardPreview(entry);
                }

                entry = new PreviewEntry { Path = summary.preview };
                _previews[summary.id] = entry;
            }

            if (entry.Texture != null)
            {
                onDone(entry.Texture);
                return;
            }

            entry.Waiters.Add(onDone);
            if (!entry.IsLoading)
            {
                entry.IsLoading = true;
                StartCoroutine(LoadPreviewRoutine(summary.id, entry));
            }
        }

        private IEnumerator LoadPreviewRoutine(int id, PreviewEntry entry)
        {
            Texture2D texture = null;
            yield return GetTexture(entry.Path, t => texture = t);
            entry.IsLoading = false;
            var current = _previews.TryGetValue(id, out var e) && e == entry;
            if (!current || texture == null)
            {
                if (texture != null) Destroy(texture); // 받는 사이 새 버전이 나옴
                if (current) _previews.Remove(id);     // 실패: 다음 요청 때 다시 받음
            }
            else
            {
                texture.wrapMode = TextureWrapMode.Clamp;
                entry.Texture = texture;
            }

            var waiters = entry.Waiters.ToArray();
            entry.Waiters.Clear();
            foreach (var waiter in waiters)
            {
                waiter(current ? texture : null);
            }
        }

        private static void DiscardPreview(PreviewEntry entry)
        {
            if (entry.Texture != null) Destroy(entry.Texture);
            entry.Texture = null;
        }

        private void OnDestroy()
        {
            foreach (var preview in _previews.Values)
            {
                DiscardPreview(preview);
            }

            _previews.Clear();
            foreach (var entry in _scans.Values)
            {
                entry.Result?.Dispose();
            }

            _scans.Clear();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private IEnumerator LoadScan(string itemId, string file, ScanEntry entry)
        {
            yield return AppConfigLoader.Load();
            if (_scanShader == null)
            {
                _scanShader = Shader.Find("Universal Render Pipeline/Simple Lit");
            }

            GlbLoader.Result result = null;
            var error = "Simple Lit 셰이더를 찾지 못함";
            for (var attempt = 1; attempt <= MaxAttempts && result == null && _scanShader != null; attempt++)
            {
                if (attempt > 1)
                {
                    yield return new WaitForSeconds(FirstRetryDelaySeconds * (1 << (attempt - 2)));
                }

                using (var request = UnityWebRequest.Get(AppConfigLoader.Current.HttpBaseUrl + "/" + file))
                {
                    request.timeout = TimeoutSeconds;
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        error = request.error;
                        continue;
                    }

                    try
                    {
                        result = GlbLoader.Load(request.downloadHandler.data, _scanShader, itemId);
                    }
                    catch (Exception e)
                    {
                        error = e.Message;
                    }
                }
            }

            entry.IsLoading = false;
            var waiters = entry.Waiters.ToArray();
            entry.Waiters.Clear();
            if (result == null)
            {
                // 실패 항목은 이번 실행 동안 남겨 같은 요청과 경고를 반복하지 않는다.
                entry.Failed = true;
                Debug.LogWarning($"[CharacterService] 스캔 '{itemId}' 로드 실패: {error}");
            }
            else
            {
                // 로더가 만든 템플릿도 서비스처럼 씬 전환을 넘어 유지한다.
                DontDestroyOnLoad(result.Template);
                entry.Result = result;
                entry.RefCount += waiters.Length;
                Debug.Log($"[CharacterService] 스캔 '{itemId}' 다운로드 완료");
            }

            // 먼저 모든 참조를 예약해 앞선 콜백이 바로 해제해도 뒤의 결과가 살아 있게 한다.
            foreach (var waiter in waiters)
            {
                waiter(result);
            }
        }

        private void UpdateVersions(CharacterSummary[] list)
        {
            foreach (var summary in list)
            {
                _knownVersions[summary.id] = summary.version;

                if (!_entries.TryGetValue(summary.id, out var entry))
                {
                    continue;
                }

                if (entry.Version == 0)
                {
                    // 목록을 받기 전에 받은 캐릭터: 버전만 기록한다.
                    entry.Version = summary.version;
                }
                else if (summary.version > entry.Version)
                {
                    // 구버전은 쓰는 쪽이 Release할 때까지 살려 두고, 다음 Acquire는 새로 받는다.
                    _entries.Remove(summary.id);
                    Debug.Log($"[CharacterService] 캐릭터 {summary.id} 새 버전 v{summary.version}");
                    CharacterUpdated?.Invoke(summary.id);
                }
            }
        }

        private IEnumerator LoadCharacter(int id, Entry entry)
        {
            LoadedCharacter result = null;
            var query = entry.Version > 0 ? $"?v={entry.Version}" : "";

            for (var attempt = 1; attempt <= MaxAttempts && result == null; attempt++)
            {
                if (attempt > 1)
                {
                    yield return new WaitForSeconds(FirstRetryDelaySeconds * (1 << (attempt - 2)));
                }

                if (!_entries.TryGetValue(id, out var active) || active != entry) break;
                string text = null;
                yield return GetText($"/characters/{id}.json{query}", t => text = t);
                var data = ParseData(id, text);
                if (data == null)
                {
                    Debug.LogWarning($"[CharacterService] 캐릭터 {id} JSON 받기 실패 ({attempt}/{MaxAttempts})");
                    continue;
                }

                Texture2D texture = null;
                yield return GetTexture($"/characters/{id}.png{query}", t => texture = t);
                if (texture == null)
                {
                    Debug.LogWarning($"[CharacterService] 캐릭터 {id} 텍스처 받기 실패 ({attempt}/{MaxAttempts})");
                    continue;
                }

                texture.name = $"Character_{id}_v{entry.Version}";
                result = new LoadedCharacter(id, entry.Version, data, texture);
            }

            entry.IsLoading = false;
            var waiters = entry.Waiters.ToArray();
            entry.Waiters.Clear();

            if (result == null)
            {
                if (_entries.TryGetValue(id, out var current) && current == entry)
                {
                    _entries.Remove(id);
                }
            }
            else
            {
                entry.Character = result;
                entry.RefCount += waiters.Length;
                _loaded[result] = entry;
            }

            foreach (var waiter in waiters)
            {
                waiter(result);
            }
        }

        private static CharacterData ParseData(int id, string text)
        {
            if (text == null)
            {
                return null;
            }

            try
            {
                var data = JsonUtility.FromJson<CharacterData>(text);
                if (data == null)
                {
                    return null;
                }

                data.accessories ??= new List<AccessoryEntry>();
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CharacterService] 캐릭터 {id} JSON 파싱 실패: {e.Message}");
                return null;
            }
        }

        private static IEnumerator GetText(string path, Action<string> onDone)
        {
            yield return AppConfigLoader.Load();

            using (var request = UnityWebRequest.Get(AppConfigLoader.Current.HttpBaseUrl + path))
            {
                request.timeout = TimeoutSeconds;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[CharacterService] GET {request.url} 실패: {request.error}");
                    onDone(null);
                    yield break;
                }

                onDone(request.downloadHandler.text);
            }
        }

        private static IEnumerator GetTexture(string path, Action<Texture2D> onDone)
        {
            yield return AppConfigLoader.Load();

            // nonReadable: CPU 쪽 사본을 버려 메모리 절약
            using (var request = UnityWebRequestTexture.GetTexture(AppConfigLoader.Current.HttpBaseUrl + path, true))
            {
                request.timeout = TimeoutSeconds;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[CharacterService] GET {request.url} 실패: {request.error}");
                    onDone(null);
                    yield break;
                }

                onDone(DownloadHandlerTexture.GetContent(request));
            }
        }
    }
}
