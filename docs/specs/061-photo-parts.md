# 061 — 사진 관리 단순화 (날짜·파트)

상태: 완료
담당: Claude
검토: 생략

## 목표
031·041의 행사 발급·PC 승인·카드 인쇄·촬영 시작/중지/수령 종료를 없앤다. 사진은 **날짜 + 파트(1파트, 2파트, …)** 로 나누고, 운영자는 관리 화면 [사진] 탭에서 파트 번호만 바꾼다.

## 범위
- 수정: `3D_Paninting/Server/photo_sessions.py`, `photo_pages.py`, `photos.py`, `main.py`, `static/launcher-management.{html,js}`, `tests/test_photos.py`, `README.md`
- PaintWorld 문서: `AGENTS.md`(+`docs/agent-rules.md`), `docs/server-pc-setup.md`, `docs/event-1218.md`, `docs/BOARD.md`
- 건드리지 않음: 색칠 앱(`PhotoDialog`)·Quest `PhotoCamera` — 응답 모양을 그대로 유지해 다시 빌드하지 않는다. 관제 앱 [사진 카드] 버튼은 서버가 `/manage?tab=photos`로 넘긴다.

## 설계
- `data/photo_parts.json` = `{"secret": 64자 hex, "parts": {"2026-12-18": 2}}`. 날짜는 서버 PC 시계, 기록이 없으면 1파트.
- 저장 폴더 `data/photos/{YYYY-MM-DD}/{파트}/`. 예전 `{행사}/{am|pm}/`·미분류 사진은 관리 화면에서 그대로 보인다.
- 업로드 키 = HMAC(secret, "upload|날짜|파트") 32자. 오늘 1~20파트 키 모두 받음(파트를 바꾼 뒤 늦게 도착한 사진은 원래 파트로).
- 열람 코드 = HMAC(secret, "view|날짜|파트|번호") base64url 32자. 저장하지 않고 계산. 오늘 지금 파트 + 사진 폴더가 있는 날짜·파트에서 찾는다. 만료 없음.
- `/api/photos/session` → `{group: "N파트", sessionId}` (항상 있음).
- `/api/photos/station` → 승인 없이 항상 `ready`(show=false면 `approved`). `X-Photo-Station` 헤더는 무시.
- `GET /api/photos` → `current: {date, part}` 추가. `POST /api/photos/part` JSON `{"part": 1~20}` (관리 화면 전용, `require_manage` + JSON만).
- `/photos/cards` GET → 307 `/manage?tab=photos`. 카드 인쇄·발급·승인 코드 삭제.
- 관리 화면 [사진]: 날짜 선택(오늘 먼저) · 파트 선택 · "지금 촬영 N파트 [◀] [다음 파트 ▶]".

## 위험
- 승인을 없애므로 서버에 닿는 누구나 번호만 알면 그 번호의 사진 QR을 받는다(045로 이미 같은 조 다른 번호는 볼 수 있었고, 사진은 게임 화면). 사용자 결정(2026-12-17).

## 완료 조건
- [x] 서버 pytest 전체 통과 (183)
- [x] 임시 서버에서 업로드·파트 바꾸기·늦은 업로드·station·관리 화면 확인 (curl, headless Chrome)
- [x] 문서 갱신
- [ ] A PC 반영 후 색칠 앱·휴대폰 실기 수령 (040)
