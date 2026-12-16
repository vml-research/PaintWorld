# 033 — 저장 실패 시 포인트와 인덱스 일관성

상태: 완료
담당: Claude
검토: 생략

## 목표
[028 검토 보고서](../reviews/028-codex-review.md) · R1

서버가 저장에 실패한 경우 조회 내용도 직전 성공 상태에 머물게 한다. 5점 적립을 재시도했을 때 한 번만 반영되도록 한다.

## 범위
- 수정 — `3D_Paninting/Server/storage.py`, `points.py`, `tests/test_points.py`, `tests/test_api_v2.py`. 필요하면 `tests/test_storage.py`를 추가한다.
- 실제 `data/`, 파일 포맷, 가격 정책과 업로드 규약은 유지한다. 응답 유실 후 중복 처리와 조 전환 순서 변경(D1)은 제외한다.

## 재사용할 기존 코드
- `_write_json_atomic`, `CharacterStore.save`, `ScanStore.add/remove`, `PointsStore.add_many/reset`의 잠금과 기존 원자적 파일 교체를 이용한다.

## 설계
- 잠금 안에서 현재 인덱스를 복사하고 수정할 중첩 항목도 분리한다. 새 내용으로 파일 교체가 성공한 뒤 메모리 참조를 교체한다. 초기화도 같은 순서를 적용한다.
- 캐릭터 이전 버전과 삭제할 스캔의 실제 파일은 새 인덱스가 확정될 때까지 보존한다. 실패 시 해당 작업이 만든 미등록 파일만 정리한다. 성공 후 남은 파일 정리 실패가 이미 성공한 적립이나 등록을 재실행시키지 않게 한다.
- Windows에서 일시적인 교체 실패에만 최초 시도 후 짧은 제한 재시도(예시 20ms·50ms)를 허용한다. 권한 오류를 무시하지 않는다. 비동기 요청 처리 중 잠자기로 이벤트 루프를 막지 않도록 호출 위치를 확인하고 필요시 `main.py`의 기존 스레드풀 방식을 쓴다.

## 완료 조건
- [x] 교체 실패 직후와 재시작 뒤 조회 결과가 같다. 5점 실패→재시도 성공의 최종값은 5점이다.
- [x] 캐릭터 저장, 스캔 등록·삭제, 포인트 일괄 적립·초기화가 실패하면 이전 데이터가 유지된다. 전체 pytest 통과.

## 확인 절차
1. `D:/Unity/3D_Paninting/Server`에서 임시 데이터로 해당 테스트를 먼저 실행한 뒤 `uv run pytest` 전체를 확인한다.
2. `tmp_path`와 `monkeypatch`로 잠깐 실패 후 성공하는 경우와 끝까지 실패하는 경우를 분리한다. 실제 파일 권한은 바꾸지 않는다.
3. 기존 `test_library_limit_reserves_queued_and_converting_jobs`를 반복하고 여러 번호 일괄 적립 중 실패, 파일 재로딩과 다음 정상 저장을 검증한다.

## 결과 (2026-12-16 Claude)
- `_write_json_atomic`: `PermissionError`일 때만 20 ms·50 ms 두 번 다시 교체, 그래도 실패하면 예외 + `.tmp` 삭제. 다른 오류는 재시도 없음.
- `PointsStore.add_many/reset`, `CharacterStore.save`, `ScanStore.add/remove`: 복사본을 고쳐 파일 교체가 성공한 뒤에만 메모리를 바꿈. 실패하면 이번에 만든 버전·GLB·썸네일만 지우고 이전 파일은 그대로. 스캔 삭제는 인덱스 확정 뒤 파일을 지우고, 파일 삭제 실패는 무시(삭제 성공 유지).
- `main.py` `/api/points`: 재시도 잠자기가 이벤트 루프를 막지 않게 `run_in_threadpool`.
- 확인: `tests/test_storage.py` 8개(5점 실패 → 재시도 = 5, 일시 실패 재시도, 다른 오류 재시도 안 함, 초기화 실패, API 500 뒤 재시도, 캐릭터·스캔 등록·삭제 실패와 재시작 뒤 같은 결과, 파일 삭제 실패), `test_library_limit_reserves_queued_and_converting_jobs` 3번 반복, 전체 pytest 181개 통과.
