using JobExperienceWorld.UI;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using JobExperienceWorld.Character;
using JobExperienceWorld.Config;
using JobExperienceWorld.DebugTools;
using JobExperienceWorld.Network;
using JobExperienceWorld.World;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace JobExperienceWorld.Player
{
    /// <summary>
    /// 손 카메라 (광장 구역에서만, 이 기기에서만 — 네트워크 없음).
    /// VR: 주로 쓰는 손 A/X 꺼내기·넣기, 그 손 트리거 촬영, 그립 셀카 전환. 데스크톱: P 꺼내기, 왼쪽 클릭 촬영, V 셀카.
    /// 카메라 뒷면 화면에 미리보기(두 프레임에 한 번), 촬영하면 1280×960 JPG를 캐릭터 서버 POST /api/photos로 보낸다.
    /// 내 아바타는 평소 내 눈에 숨겨져 있어서, 사진 카메라가 그리는 동안만 보이게 하고 눈에 붙은 것(비네트·페이드)은 가린다.
    /// </summary>
    public class PhotoCamera : MonoBehaviour
    {
        [SerializeField] private Material _bodyMaterial;
        [SerializeField] private Material _lensMaterial;
        [Tooltip("URP Unlit. 실행 중 인스턴스를 만들어 미리보기 텍스처를 넣는다")]
        [SerializeField] private Material _screenMaterial;

        private const int PreviewWidth = 320, PreviewHeight = 240, PhotoWidth = 1280, PhotoHeight = 960, JpgQuality = 85, MaxPending = 10;
        private const float FreezeTime = 0.8f, FlashTime = 0.08f, RetryInterval = 10f, TriggerPress = 0.55f;
        private static readonly Vector3 HoldPosition = new Vector3(0f, 0.04f, 0.07f);
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        public static PhotoCamera Local { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Local = null;

        /// <summary>카메라를 꺼내 들고 있는가 (다른 입력과 겹치지 않게 확인용)</summary>
        public bool IsOut => _out;

        private OVRCameraRig _rig;
        private GameObject _model;
        private Camera _camera;
        private Material _screen;
        private RenderTexture _preview, _photo, _photoResolved;
        private TextMesh _status;
        private AudioSource _audio;
        private AudioClip _shutterClip;
        private bool _out, _selfie, _capturing, _shooting, _triggerWas, _gripWas;
        private float _freezeUntil, _flashUntil, _statusUntil, _nextRetry, _hapticUntil;

        [System.Serializable]
        private sealed class PhotoSession
        {
            public string sessionId = "";
            public string group = "";
        }

        [System.NonSerialized] private PhotoSession _session;
        private int _cameraGeneration;
        private string _sessionHint, _rejected;

        private sealed class PendingPhoto
        {
            public readonly string SessionId, Group;
            public readonly int CharacterId;
            public readonly byte[] Jpeg;

            public PendingPhoto(PhotoSession session, int characterId, byte[] jpeg)
            {
                SessionId = session.sessionId;
                Group = session.group;
                CharacterId = characterId;
                Jpeg = jpeg;
            }
        }

        private readonly Queue<PendingPhoto> _pending = new Queue<PendingPhoto>();
        private UnityWebRequest _upload;
        private PendingPhoto _uploading;
        private int Remaining => _pending.Count + (_uploading != null ? 1 : 0) + (_capturing ? 1 : 0);

        private CharacterAppearance _avatar;
        private readonly List<Renderer> _eyeRenderers = new List<Renderer>();
        private readonly List<Renderer> _hiddenEye = new List<Renderer>();

        private bool Desktop => PlayerLocomotion.Local != null && PlayerLocomotion.Local.IsDesktopMode;

        private void Awake()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                enabled = false; // 헤드리스 서버
                return;
            }

            Local = this;
            _rig = GetComponent<OVRCameraRig>();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            PutAway();
        }

        private void OnDestroy()
        {
            if (Local == this) Local = null;
            _upload?.Dispose();
            if (_model != null) Destroy(_model);
            if (_screen != null) Destroy(_screen);
            foreach (var rt in new[] { _preview, _photo, _photoResolved })
            {
                if (rt != null) Destroy(rt);
            }

            if (_shutterClip != null) Destroy(_shutterClip);
        }

        private void Update()
        {
            UpdateUpload();
            var allowed = _rig != null && NetworkPlayer.Local != null && (WorldZones.Instance == null || WorldZones.Instance.Current == 0);
            if (!allowed)
            {
                PutAway();
                return;
            }

            var desktop = Desktop;
            var keyboard = Keyboard.current;
            if (desktop ? !DesktopMenu.BlocksInput && keyboard != null && keyboard.pKey.wasPressedThisFrame : OVRInput.GetDown(ControlSettings.SpecialButton))
            {
                if (_out) PutAway();
                else TakeOut();
            }

            if (!_out) return;

            AttachToHand(desktop);
            var trigger = desktop ? Mouse.current != null && DesktopMenu.Pressed(Mouse.current.leftButton) : OVRInput.Get(ControlSettings.FireTrigger) > TriggerPress;
            var grip = desktop ? keyboard != null && DesktopMenu.Pressed(keyboard.vKey) : OVRInput.Get(ControlSettings.MainGrip) > TriggerPress;
            if (trigger && !_triggerWas && !_capturing) StartCoroutine(Shoot());
            if (grip && !_gripWas) SetSelfie(!_selfie);
            _triggerWas = trigger;
            _gripWas = grip;

            // 미리보기는 두 프레임에 한 번, 찍은 직후엔 잠깐 멈춘 화면
            if (!_shooting) _camera.enabled = Time.time >= _freezeUntil && (Time.frameCount & 1) == 0;
            _screen.SetTexture(BaseMapId, Time.time < _flashUntil ? Texture2D.whiteTexture : _preview);
            if (_statusUntil > 0f && Time.time > _statusUntil)
            {
                _statusUntil = 0f;
                _status.text = Hint();
            }

            if (_hapticUntil > 0f && Time.time > _hapticUntil && !desktop)
            {
                _hapticUntil = 0f;
                OVRInput.SetControllerVibration(0f, 0f, ControlSettings.MainController);
            }
        }

        private string Hint()
        {
            var info = _session == null ? _sessionHint : _session.group;
            if (Remaining > 0) return $"{info} · 전송 대기 {Remaining}장";
            if (_session == null) return info;
            return info + (Desktop ? " · 클릭 촬영 · V 셀카 · P 넣기" : ControlSettings.LeftHanded ? " · 트리거 촬영 · 그립 셀카 · X 넣기" : " · 트리거 촬영 · 그립 셀카 · A 넣기");
        }

        private IEnumerator CheckSession(int generation)
        {
            PhotoSession current = null;
            if (AppConfigLoader.Current != null)
            {
                using var request = UnityWebRequest.Get(AppConfigLoader.Current.HttpBaseUrl + "/api/photos/session");
                request.timeout = 5;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    try { current = JsonUtility.FromJson<PhotoSession>(request.downloadHandler.text); }
                    catch (System.ArgumentException) { Debug.LogWarning("[PhotoCamera] 촬영 조 응답 오류"); }
                }
            }

            if (!_out || generation != _cameraGeneration) yield break;
            if (current == null || string.IsNullOrEmpty(current.sessionId) || string.IsNullOrEmpty(current.group))
            {
                _sessionHint = current == null ? "촬영 조 확인 실패 · 카메라를 다시 꺼내 주세요" : "지금은 촬영 시간이 아니에요 · 안내 후 다시 꺼내 주세요";
                _session = null;
            }
            else if (_session != null && _session.sessionId != current.sessionId)
            {
                _sessionHint = "촬영 조가 바뀌었어요 · 카메라를 다시 꺼내 주세요";
                _session = null;
            }
            else
            {
                _session = current;
            }

            if (_statusUntil == 0f) _status.text = Hint();
        }

        private void TakeOut()
        {
            if (_model == null) Build();
            _out = true;
            _session = null;
            _sessionHint = "촬영 조 확인 중";
            _triggerWas = _gripWas = true; // 꺼낸 순간 이미 눌린 트리거로 찍히지 않게
            _avatar = NetworkPlayer.Local.GetComponentInChildren<CharacterAppearance>(true);
            _eyeRenderers.Clear();
            _rig.centerEyeAnchor.GetComponentsInChildren(true, _eyeRenderers);
            _eyeRenderers.RemoveAll(r => r.transform.IsChildOf(_model.transform));
            _status.text = Hint();
            _statusUntil = 0f;
            _model.SetActive(true);
            SetSelfie(false);
            if (!string.IsNullOrEmpty(_rejected))
            {
                ShowStatus(_rejected);
                _rejected = null;
            }
            StartCoroutine(CheckSession(_cameraGeneration));
        }

        private void PutAway()
        {
            if (!_out) return;
            _out = false;
            _cameraGeneration++;
            _session = null;
            _shooting = false;
            if (_model != null) _model.SetActive(false);
            if (_hapticUntil > 0f && !Desktop) OVRInput.SetControllerVibration(0f, 0f, ControlSettings.MainController);
            _hapticUntil = 0f;
        }

        private void AttachToHand(bool desktop)
        {
            var anchor = desktop ? _rig.centerEyeAnchor : ControlSettings.MainHandAnchor(_rig);
            if (_model.transform.parent != anchor) _model.transform.SetParent(anchor, false);
            _model.transform.localPosition = desktop ? NetworkPlayer.DesktopRightHand + new Vector3(0f, 0.05f, 0.05f) : HoldPosition;
            _model.transform.localRotation = Quaternion.identity;
        }

        private void SetSelfie(bool selfie)
        {
            _selfie = selfie;
            // 앞면 렌즈(+z) ↔ 화면 쪽 렌즈(−z, 화면 위). 셀카 미리보기는 거울처럼 좌우를 뒤집어 보여 준다 (저장 사진은 그대로).
            _camera.transform.localPosition = selfie ? new Vector3(0f, 0.032f, -0.02f) : new Vector3(0.035f, 0.012f, 0.03f);
            _camera.transform.localRotation = selfie ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            _camera.fieldOfView = selfie ? 75f : 55f; // 셀카는 팔 길이에서 찍으니 넓게
            _screen.SetTextureScale(BaseMapId, new Vector2(selfie ? -1f : 1f, 1f));
            _screen.SetTextureOffset(BaseMapId, new Vector2(selfie ? 1f : 0f, 0f));
        }

        // ───────────── 찍기 ─────────────

        private IEnumerator Shoot()
        {
            var session = _session;
            if (session == null || string.IsNullOrEmpty(session.sessionId))
            {
                ShowStatus(Hint());
                yield break;
            }

            // 첫 프레임 대기 전에 서버가 확정한 번호와 한 자리만 예약한다.
            var player = NetworkPlayer.Local;
            var characterId = player != null ? player.CharacterId : 0;
            if (characterId != LocalPlayerChoice.CharacterId)
            {
                ShowStatus("캐릭터 변경 중 · 잠시 기다려 주세요");
                yield break;
            }

            if (characterId < 1 || characterId > 99)
            {
                ShowStatus("캐릭터를 먼저 선택해 주세요");
                yield break;
            }

            if (Remaining >= MaxPending)
            {
                ShowStatus($"전송 대기 {MaxPending}장 · 잠시 기다려 주세요");
                yield break;
            }

            try
            {
                _capturing = true;
                // 카메라를 꺼내 둔 채 조가 바뀌어도 이전 조로 새 촬영을 보내지 않는다.
                var generation = _cameraGeneration;
                yield return CheckSession(generation);
                if (generation != _cameraGeneration || !_out) yield break;
                if (_session == null)
                {
                    ShowStatus(_sessionHint);
                    yield break;
                }
                if (player == null || player != NetworkPlayer.Local || player.CharacterId != characterId ||
                    LocalPlayerChoice.CharacterId != characterId)
                {
                    ShowStatus("캐릭터 변경 중 · 다시 촬영해 주세요");
                    yield break;
                }

                _shooting = true;
                _camera.targetTexture = _photo;
                _camera.enabled = true;
                yield return new WaitForEndOfFrame();
                _camera.enabled = false;
                _camera.targetTexture = _preview;
                _shooting = false;
                if (!_out || generation != _cameraGeneration)
                {
                    yield break;
                }

                _freezeUntil = Time.time + FreezeTime;
                _flashUntil = Time.time + FlashTime;
                Graphics.Blit(_photo, _photoResolved); // MSAA 풀기 (AsyncGPUReadback은 MSAA 텍스처를 못 읽는다)
                Graphics.Blit(_photoResolved, _preview); // 화면에 찍힌 사진을 잠깐 보여 준다
                _audio.PlayOneShot(_shutterClip);
                if (!Desktop)
                {
                    OVRInput.SetControllerVibration(0.5f, 0.6f, ControlSettings.MainController);
                    _hapticUntil = Time.time + 0.08f;
                }

                var request = AsyncGPUReadback.Request(_photoResolved, 0, TextureFormat.RGBA32);
                yield return new WaitUntil(() => request.done);
                if (request.hasError)
                {
                    ShowStatus("사진을 읽지 못했어요 · 다시 촬영해 주세요");
                    Debug.LogWarning("[PhotoCamera] 사진 읽기 실패 (AsyncGPUReadback)");
                    yield break;
                }

                var pixels = request.GetData<byte>().ToArray();
                // sRGB 텍스처 바이트를 그대로 JPG에 쓴다 (UNorm으로 넘겨 다시 변환하지 않게)
                var encode = Task.Run(() => ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_UNorm, PhotoWidth, PhotoHeight, 0, JpgQuality));
                yield return new WaitUntil(() => encode.IsCompleted);
                if (encode.IsCanceled || encode.IsFaulted || encode.Result == null || encode.Result.Length == 0)
                {
                    ShowStatus("사진을 만들지 못했어요 · 다시 촬영해 주세요");
                    Debug.LogWarning($"[PhotoCamera] JPG 만들기 실패: {encode.Exception?.GetBaseException().Message}");
                    yield break;
                }

                _pending.Enqueue(new PendingPhoto(session, characterId, encode.Result));
            }
            finally
            {
                _capturing = false;
            }

            ShowStatus($"촬영 완료 · 전송 대기 {Remaining}장");
        }

        private void ShowStatus(string text)
        {
            if (_status == null) return;
            _status.text = text;
            _statusUntil = Time.time + 2.5f;
        }

        // ───────────── 보내기 ─────────────

        private void UpdateUpload()
        {
            if (_upload != null)
            {
                if (!_upload.isDone) return;
                var ok = _upload.result == UnityWebRequest.Result.Success;
                var photo = _uploading;
                _uploading = null;
                if (ok)
                {
                    ShowStatus($"{photo.Group} {photo.CharacterId}번 전송 완료 · 남은 사진 {Remaining}장");
                }
                else if (_upload.responseCode >= 400 && _upload.responseCode < 500 &&
                         _upload.responseCode != 408 && _upload.responseCode != 429)
                {
                    var message = $"{photo.Group} {photo.CharacterId}번 저장 거절 · 운영자에게 알려 주세요";
                    Debug.LogWarning($"[PhotoCamera] {message} ({_upload.responseCode})");
                    if (_out) ShowStatus(message);
                    else _rejected = message;
                }
                else
                {
                    Debug.LogWarning($"[PhotoCamera] 사진 업로드 실패 ({_upload.responseCode} {_upload.error}), {RetryInterval:0}초 뒤 다시 보냄");
                    _pending.Enqueue(photo);
                    _nextRetry = Time.time + RetryInterval;
                    ShowStatus($"전송 대기 {Remaining}장 · 잠시 후 재시도");
                }

                _upload.Dispose();
                _upload = null;
            }

            if (_pending.Count == 0 || Time.time < _nextRetry || AppConfigLoader.Current == null) return;
            _uploading = _pending.Dequeue();
            var form = new WWWForm();
            form.AddField("device", LogShipper.Device());
            form.AddField("characterId", _uploading.CharacterId);
            form.AddField("sessionId", _uploading.SessionId);
            form.AddBinaryData("file", _uploading.Jpeg, "photo.jpg", "image/jpeg");
            _upload = UnityWebRequest.Post(AppConfigLoader.Current.HttpBaseUrl + "/api/photos", form);
            _upload.timeout = 15;
            _upload.SendWebRequest();
        }

        // ───────────── 셀카: 사진 카메라가 그릴 때만 내 아바타를 보이고, 눈에 붙은 것은 가린다 ─────────────

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || camera == null) return;
            if (_avatar != null) _avatar.SetVisualsHidden(false);
            _hiddenEye.Clear();
            foreach (var r in _eyeRenderers)
            {
                if (r != null && r.enabled && !r.forceRenderingOff)
                {
                    r.forceRenderingOff = true;
                    _hiddenEye.Add(r);
                }
            }
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera || camera == null) return;
            if (_avatar != null) _avatar.SetVisualsHidden(true);
            foreach (var r in _hiddenEye)
            {
                if (r != null) r.forceRenderingOff = false;
            }

            _hiddenEye.Clear();
        }

        // ───────────── 모델 ─────────────

        private void Build()
        {
            _model = new GameObject("PhotoCamera");
            Part(PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.13f, 0.085f, 0.035f), Quaternion.identity, _bodyMaterial);
            Part(PrimitiveType.Cylinder, new Vector3(0.035f, 0.012f, 0.022f), new Vector3(0.042f, 0.008f, 0.042f), Quaternion.Euler(90f, 0f, 0f), _lensMaterial);
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.032f, -0.0178f), new Vector3(0.012f, 0.001f, 0.012f), Quaternion.Euler(90f, 0f, 0f), _lensMaterial);

            _preview = new RenderTexture(PreviewWidth, PreviewHeight, 24, GraphicsFormat.R8G8B8A8_SRGB) { name = "PhotoPreview" };
            _photo = new RenderTexture(new RenderTextureDescriptor(PhotoWidth, PhotoHeight, GraphicsFormat.R8G8B8A8_SRGB, 24) { msaaSamples = 4 }) { name = "PhotoShot" };
            _photoResolved = new RenderTexture(PhotoWidth, PhotoHeight, 0, GraphicsFormat.R8G8B8A8_SRGB) { name = "PhotoShotResolved" };
            _screen = new Material(_screenMaterial);
            var screen = Part(PrimitiveType.Quad, new Vector3(0f, -0.004f, -0.0179f), new Vector3(0.112f, 0.065f, 1f), Quaternion.identity, _screen);
            screen.name = "Screen";

            var lens = new GameObject("Lens");
            lens.transform.SetParent(_model.transform, false);
            _camera = lens.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.targetTexture = _preview;
            _camera.nearClipPlane = 0.03f;
            _camera.farClipPlane = _rig.centerEyeAnchor.TryGetComponent<Camera>(out var eye) ? eye.farClipPlane : 1000f;
            _camera.depth = -10f;
            _camera.allowHDR = false;
            var data = _camera.GetUniversalAdditionalCameraData();
            data.allowXRRendering = false; // 헤드셋 두 눈이 아니라 RenderTexture 한 장에 그린다
            data.renderPostProcessing = false;
            data.renderShadows = false;

            var label = new GameObject("Status");
            label.transform.SetParent(_model.transform, false);
            label.transform.localPosition = new Vector3(0f, 0.058f, -0.0175f);
            _status = label.AddComponent<TextMesh>();
            var font = UiFeedback.Regular;
            _status.font = font;
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            _status.anchor = TextAnchor.LowerCenter;
            _status.alignment = TextAlignment.Center;
            _status.fontSize = 48;
            _status.characterSize = 0.0012f;
            _status.color = UiPalette.Text;

            _audio = _model.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _shutterClip = CreateShutterClip();
            _model.SetActive(false);
        }

        private GameObject Part(PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_model.transform, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // 셔터 소리: 짧은 딸깍 두 번 (오디오 파일 없이 합성)
        private static AudioClip CreateShutterClip()
        {
            const int rate = 44100;
            var samples = new float[(int)(rate * 0.16f)];
            var random = new System.Random(77);
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)rate;
                var click = Mathf.Exp(-t * 90f) + 0.7f * (t > 0.07f ? Mathf.Exp(-(t - 0.07f) * 70f) : 0f);
                samples[i] = ((float)random.NextDouble() * 2f - 1f) * click * 0.5f;
            }

            var clip = AudioClip.Create("PhotoShutter", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
