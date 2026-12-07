using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace JobExperienceWorld.Server
{
    /// <summary>
    /// 게임 서버(Server·Host)에서 번 장식 포인트를 PC 번호(캐릭터 id)별로 모아 10초마다 캐릭터 서버 POST /api/points로 보낸다 (지시서 026).
    /// 캐릭터 서버는 적립을 127.0.0.1에서만 받으므로, 설정의 서버 IP와 상관없이 늘 같은 PC(127.0.0.1)로 보낸다.
    /// 네트워크 오류·5xx면 모아 둔 채 다음에 다시, 4xx(잘못된 요청)면 경고하고 버린다.
    /// </summary>
    public class PointsReporter : MonoBehaviour
    {
        private const float SendInterval = 10f;
        private const int MaxAddPerItem = 500; // 서버 검사와 같음, 넘는 몫은 다음 전송으로
        public const int MaxPcId = 99; // 캐릭터 서버 MAX_PC_ID와 같음

        [Serializable]
        private class Item
        {
            public int id;
            public int add;
            public string reason;
        }

        [Serializable]
        private class Batch
        {
            public Item[] items;
        }

        private static readonly Dictionary<(int id, string reason), int> _pending = new Dictionary<(int, string), int>();

        public static PointsReporter Instance { get; private set; }

        private string _baseUrl;
        private int _generation; // ResetAll마다 +1: 초기화 전에 보낸 몫으로 초기화 뒤 적립을 빼지 않게

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _pending.Clear();
            Instance = null;
        }

        public static PointsReporter Create(int httpPort)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("PointsReporter");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PointsReporter>();
            Instance._baseUrl = $"http://127.0.0.1:{httpPort}";
            return Instance;
        }

        /// <summary>
        /// 서버에서만 부른다. 캐릭터 없이 입장(id &lt; 1)이거나 PC 번호 범위(1~MaxPcId) 밖이면 적립하지 않고 false.
        /// 범위 밖 id가 한 건이라도 묶음에 들면 캐릭터 서버가 묶음 전체를 400으로 거절해 다른 학생 몫까지 사라진다.
        /// </summary>
        public static bool Add(int characterId, int amount, string reason)
        {
            if (Instance == null || characterId < 1 || characterId > MaxPcId || amount <= 0) return false;
            var key = (characterId, reason ?? "");
            _pending.TryGetValue(key, out var current);
            _pending[key] = current + amount;
            return true;
        }

        /// <summary>모든 PC 번호의 포인트를 지운다. 아직 안 보낸 적립도 버린다 (초기화 뒤 다시 올라가지 않게).</summary>
        public void ResetAll(Action<bool> done)
        {
            _pending.Clear();
            _generation++;
            StartCoroutine(Post("/api/points/reset", "{}", code => done?.Invoke(code == 200)));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private IEnumerator Start()
        {
            var wait = new WaitForSecondsRealtime(SendInterval);
            while (true)
            {
                yield return wait;
                if (_pending.Count == 0) continue;

                var sent = new List<((int id, string reason) key, int add)>();
                foreach (var pair in _pending) sent.Add((pair.Key, Math.Min(pair.Value, MaxAddPerItem)));
                var batch = new Batch { items = sent.ConvertAll(s => new Item { id = s.key.id, add = s.add, reason = s.key.reason }).ToArray() };

                long status = 0;
                var generation = _generation;
                yield return Post("/api/points", JsonUtility.ToJson(batch), code => status = code);
                if (generation == _generation && (status == 200 || (status >= 400 && status < 500)))
                {
                    if (status != 200) Debug.LogWarning($"[PointsReporter] 포인트 적립 거절 ({status}), {sent.Count}건 버림");
                    // 보낸 몫만 뺀다: 보내는 동안 Add로 더해진 몫은 다음에 보낸다.
                    foreach (var (key, add) in sent)
                    {
                        if (!_pending.TryGetValue(key, out var left)) continue;
                        if (left <= add) _pending.Remove(key);
                        else _pending[key] = left - add;
                    }
                }
            }
        }

        private IEnumerator Post(string path, string json, Action<long> done)
        {
            using var request = new UnityWebRequest(_baseUrl + path, "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 5;
            yield return request.SendWebRequest();
            done(request.result == UnityWebRequest.Result.ConnectionError ? 0 : request.responseCode);
        }
    }
}
