# 021 — 사진을 QR로 휴대폰에 받기

상태: 완료
<!-- 담당: Claude / Codex / 누구나. 검토: 필요 / 생략 (필요면 구현 완료 → 다른 에이전트가 검토 완료) -->
담당: Claude
검토: 생략

## 목표
손 카메라 사진은 지금 서버 PC `data/photos`에 모이기만 한다. 학생이 자리에 놓인 카드의 QR 두 개를 찍어 ① 행사 Wi-Fi에 접속하고 ② 자기 번호 사진 페이지에서 휴대폰으로 받는다.

사용자 결정 (2026-11-25): QR로 Wi-Fi 연결과 사이트 접속. 직접 전송은 연락처가 없어 하지 않는다.

## 범위
- 수정할 파일 (`D:/Unity/3D_Paninting/Server`):
  - `main.py` — 라우트 추가
  - `photos.py` — 번호별 목록, 파일 이름 검증
  - `pyproject.toml` (+ 잠금 파일) — `segno` 의존성
  - `README.md` — API 표
  - `tests/` — 새 테스트
- 새로 만들 파일: `static/photos.html`(또는 서버에서 만든 HTML), `static/photo_cards.html`
- 수정할 파일 (`PaintWorld`):
  - `Assets/Editor/WorldBuilder.cs:289` 광장 안내판 문구
  - `Assets/_Project/Scripts/Server/ServerConsole.cs` — "사진 카드" 버튼 (`http://127.0.0.1:{httpPort}/photos/cards`를 브라우저로 연다)
  - `AGENTS.md` 서버 API 표
- 건드리면 안 되는 것: `POST /api/photos` 형식 (Quest APK가 이미 쓴다)

## 재사용할 기존 코드
- `photos.py` — 저장 이름 규칙 `{NN}번_{YYYYMMDD-HHMMSS}_{device}.jpg`, `data/photos/`
- `main.py`의 `/download` 페이지 — 정적 HTML 내주는 방식, 서버 주소를 요청 Host로 쓰는 방식

## 설계
- `GET /photos/{id}` — `{id:02d}번_`으로 시작하는 사진만, 최신순, 휴대폰용 HTML.
  - 썸네일 격자: 원본 `<img loading="lazy">`. 사진이 1280×960 약 200 KB라 썸네일은 따로 만들지 않는다.
  - 각 사진에 다운로드 링크(`download` 속성)
  - "모두 받기" → `GET /photos/{id}.zip` (메모리에서 zip)
  - 사진이 없으면 "아직 사진이 없어요".
  - iOS는 `download` 속성이 약하니 "사진을 길게 눌러 저장" 안내를 한 줄 넣는다.
- `GET /photos/file/{name}` — 이름은 `photos.py`의 파일 이름 정규식으로 검증한다. `/`, `..`, 절대 경로를 거부하고 `data/photos` 안의 파일만 내준다.
- `GET /photos/cards` — A4 인쇄용. 카드는 1~20번, 한 장에 4장(2×2)이다.
  - 카드 내용: 번호, ① Wi-Fi QR, ② 사진 페이지 QR, 짧은 안내("① 찍어 와이파이 연결 → ② 찍어 사진 받기, '인터넷 없음'이 떠도 연결 유지")
  - Wi-Fi QR 문자열: `WIFI:T:WPA;S:{ssid};P:{password};;` (특수문자 `\ ; , : "`는 이스케이프)
  - 페이지 QR: `http://{EVENT_PUBLIC_HOST 또는 요청 Host}/photos/{n}`. 휴대폰은 ASUS Wi-Fi에 붙으므로 기본은 `192.168.50.100:8081`이다. 관제 PC에서 `127.0.0.1`로 열면 잘못된 주소가 들어가므로, 요청 Host가 루프백이면 `EVENT_PUBLIC_HOST` 환경 변수 → 없으면 서버 PC LAN IP를 쓴다.
  - 쿼리 `?from=1&to=20`으로 범위를 바꿀 수 있다.
- SSID·비밀번호는 환경 변수 `EVENT_WIFI_SSID`·`EVENT_WIFI_PASSWORD`에서 읽는다. 없으면 Wi-Fi QR 자리에 "설정 안 됨"을 쓴다. 저장소와 문서에는 값을 쓰지 않는다.
- QR은 `segno`로 SVG 문자열을 인라인으로 넣는다 (외부 JS·인터넷 없음).
- 광장 안내판: "사진은 선생님 PC로 모여요" → "찍은 사진은 자리의 QR로 휴대폰에 받아요".

## 완료 조건
- [x] `uv run pytest` 통과. 새 테스트: 번호별 목록 필터, 파일 제공, `..`·다른 폴더 거부, zip, 카드 HTML에 SVG 2×n개, Wi-Fi 문자열 이스케이프
- [ ] (사용자, 리허설) 휴대폰(안드로이드 1대 이상)으로 카드 QR 두 개 → 사진 저장까지 왕복
- [x] 관제 앱 "사진 카드" 버튼으로 브라우저가 열린다

## 확인 절차
- 로컬 캐릭터 서버 + 에디터 Host Play에서 사진 몇 장(캐릭터 번호 선택 후) → `/photos/{n}`
- 카드 인쇄 미리보기에서 QR 크기(한 변 4 cm 이상)를 확인한다
