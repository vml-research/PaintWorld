using System;
using UnityEngine;

namespace JobExperienceWorld.Character
{
    /// <summary>
    /// CharacterAppearance 하나에 "현재 캐릭터 ID"를 묶어 관리한다.
    /// ID가 바뀌면 CharacterService에서 받아 적용하고, 이전 캐릭터는 Release한다. 늦게 도착한 이전 결과는 버린다.
    /// 같은 ID가 서버에서 새 버전이 되면(페인팅 앱에서 다시 보내기) 새 버전을 받아 바꿔 입힌다.
    /// 다 쓰면 Dispose를 호출한다.
    /// </summary>
    public class CharacterBinding : IDisposable
    {
        public const int NoCharacter = -1;

        private readonly CharacterAppearance _appearance;
        private readonly Func<bool> _isAlive;
        private LoadedCharacter _applied;       // CharacterService에서 Acquire한 캐릭터
        private int _requestedId = NoCharacter; // 로드 중인 최신 ID
        private bool _disposed, _loading;
        private int _requestSerial;
        private float _retryDelay, _retryAt;

        public event Action<LoadedCharacter> Applied;

        /// <param name="isAlive">콜백 시점에 소유 오브젝트가 아직 유효한지 (파괴/디스폰 확인용)</param>
        public CharacterBinding(CharacterAppearance appearance, Func<bool> isAlive)
        {
            _appearance = appearance;
            _isAlive = isAlive;
            CharacterService.Instance.CharacterUpdated += HandleCharacterUpdated;
            CharacterService.Instance.CharacterListed += HandleCharacterListed;
        }

        public void Load(int characterId)
        {
            if (_disposed || characterId == _requestedId)
            {
                return;
            }

            _requestedId = characterId;
            _retryDelay = 0f;

            if (characterId == NoCharacter || _appearance == null)
            {
                _requestSerial++;
                _loading = false;
                ReleaseApplied();
                Applied?.Invoke(null);
                return;
            }

            Acquire(characterId);
        }

        private void Acquire(int characterId)
        {
            _loading = true;
            var serial = ++_requestSerial;
            var service = CharacterService.Instance;
            service.Acquire(characterId, character =>
            {
                // 같은 번호로 돌아왔거나 더 새 버전을 요청한 경우도 이전 응답은 버린다.
                if (_disposed || serial != _requestSerial || _appearance == null || !_isAlive())
                {
                    service.Release(character);
                    return;
                }

                _loading = false;
                if (character == null)
                {
                    _retryDelay = _retryDelay == 0f ? 5f : Mathf.Min(30f, _retryDelay * 2f);
                    _retryAt = Time.unscaledTime + _retryDelay;
                    if (_applied?.Id != characterId)
                    {
                        Debug.LogWarning($"[CharacterBinding] 캐릭터 {characterId} 로드 실패, 기본 모습 유지");
                        ReleaseApplied();
                        Applied?.Invoke(null);
                    }

                    return;
                }

                _retryDelay = 0f;
                ReleaseApplied();
                _appearance.Apply(character);
                _applied = character;
                Applied?.Invoke(character);
            });
        }

        /// <summary>적용 중인 캐릭터를 해제하고 기본 모습으로 되돌린다. 이후 도착하는 로드 결과도 버린다.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _retryDelay = 0f;
            _requestedId = NoCharacter;
            var service = CharacterService.Existing;
            if (service != null)
            {
                service.CharacterUpdated -= HandleCharacterUpdated;
                service.CharacterListed -= HandleCharacterListed;
            }

            ReleaseApplied();
        }

        // 새 버전을 받는 동안에는 지금(구버전) 모습을 유지하고, 도착하면 바꿔 입힌다.
        private void HandleCharacterUpdated(int id)
        {
            if (!_disposed && id == _requestedId && _appearance != null && _isAlive())
            {
                Acquire(id);
            }
        }

        // 실패 뒤 목록에서 번호가 다시 확인될 때만 재시도한다. 수동 갱신은 대기 시간을 건너뛴다.
        private void HandleCharacterListed(int id, bool manual)
        {
            if (_retryDelay == 0f || _loading || (!manual && Time.unscaledTime < _retryAt)) return;
            HandleCharacterUpdated(id);
        }

        private void ReleaseApplied()
        {
            if (_appearance != null)
            {
                _appearance.ResetToDefault();
            }

            if (_applied != null)
            {
                CharacterService.Existing?.Release(_applied);
                _applied = null;
            }
        }
    }
}
