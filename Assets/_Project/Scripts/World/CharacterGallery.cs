using System;
using System.Collections;
using JobExperienceWorld.Character;
using JobExperienceWorld.Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace JobExperienceWorld.World
{
    /// <summary>가까이 있는 동안만 전시 캐릭터를 받고, 전시관을 벗어나면 캐시 사용권을 반환한다.</summary>
    public class CharacterGallery : MonoBehaviour
    {
        [Serializable]
        public class Slot
        {
            public int id;
            public CharacterAppearance appearance;
            public AvatarAnimator animator;
            public Text label;
        }

        [SerializeField] private Slot[] _slots = Array.Empty<Slot>();
        [SerializeField] private float _activeDistance = 30f;

        private CharacterBinding[] _bindings;
        private bool[] _listed;
        private bool[] _retryLoads;
        private bool _active;
        private Coroutine _refreshRoutine;
        private float _nextRefresh;

        private void Awake()
        {
            _bindings = new CharacterBinding[_slots.Length];
            _listed = new bool[_slots.Length];
            _retryLoads = new bool[_slots.Length];
            for (var i = 0; i < _slots.Length; i++)
            {
                SetVisible(i, false);
                SetLabel(i, $"{_slots[i].id}번");
            }
        }

        private void Update()
        {
            var manager = NetworkManager.Singleton;
            var headless = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (manager != null && manager.IsServer && !manager.IsClient && headless)
            {
                gameObject.SetActive(false);
                return;
            }

            // 플레이어 루트는 원점에 있고 Feet가 실제 위치를 따라간다. 화면 있는 관제 서버는 관찰 카메라 위치로.
            var local = NetworkPlayer.Local;
            var viewer = local != null && local.Feet != null ? local.Feet : Camera.main != null ? Camera.main.transform : null;
            var active = viewer != null && (viewer.position - transform.position).sqrMagnitude <= _activeDistance * _activeDistance;
            if (active != _active)
            {
                _active = active;
                if (!active)
                {
                    ClearSlots();
                    return;
                }

                _nextRefresh = 0f;
            }

            if (_active && _refreshRoutine == null && Time.unscaledTime >= _nextRefresh)
            {
                _refreshRoutine = StartCoroutine(RefreshRoutine());
            }
        }

        private IEnumerator RefreshRoutine()
        {
            CharacterSummary[] list = null;
            yield return CharacterService.Instance.LoadList(result => list = result);
            _refreshRoutine = null;
            _nextRefresh = Time.unscaledTime + 5f;
            if (!_active || list == null)
            {
                yield break;
            }

            for (var i = 0; i < _slots.Length; i++)
            {
                var index = i;
                var slot = _slots[i];
                var character = Array.Find(list, entry => entry != null && entry.id == slot.id);
                _listed[i] = character != null;
                if (character == null)
                {
                    _bindings[i]?.Load(CharacterBinding.NoCharacter);
                    SetVisible(i, false);
                    SetLabel(i, $"{slot.id}번 · 아직 없어요");
                    continue;
                }

                if (_bindings[i] == null)
                {
                    _bindings[i] = new CharacterBinding(slot.appearance, () => this != null && _active && _listed[index]);
                    _bindings[i].Applied += applied =>
                    {
                        _retryLoads[index] = applied == null && _active && _listed[index];
                        SetVisible(index, applied != null && _active && _listed[index]);
                    };
                }

                SetLabel(i, string.IsNullOrEmpty(character.name) ? $"{slot.id}번" : $"{slot.id}번 {character.name}");
                // 실패한 ID도 Binding에는 요청 상태로 남으므로 다음 목록 갱신 때 다시 요청할 수 있게 해제한다.
                if (_retryLoads[i])
                {
                    _bindings[i].Load(CharacterBinding.NoCharacter);
                    _retryLoads[i] = false;
                }
                _bindings[i].Load(slot.id);
            }
        }

        private void SetVisible(int index, bool visible)
        {
            var slot = _slots[index];
            if (slot.appearance != null)
            {
                slot.appearance.SetVisualsHidden(!visible);
            }

            if (slot.animator != null)
            {
                slot.animator.enabled = visible;
            }
        }

        private void SetLabel(int index, string text)
        {
            if (_slots[index].label != null)
            {
                _slots[index].label.text = text;
            }
        }

        private void ClearSlots()
        {
            if (_refreshRoutine != null)
            {
                StopCoroutine(_refreshRoutine);
                _refreshRoutine = null;
            }

            for (var i = 0; i < _slots.Length; i++)
            {
                _listed[i] = false;
                _retryLoads[i] = false;
                _bindings[i]?.Load(CharacterBinding.NoCharacter);
                SetVisible(i, false);
                SetLabel(i, $"{_slots[i].id}번");
            }
        }

        private void OnDisable()
        {
            _active = false;
            ClearSlots();
        }

        private void OnDestroy()
        {
            foreach (var binding in _bindings)
            {
                binding?.Dispose();
            }
        }
    }
}
