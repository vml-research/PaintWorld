# 045 — 내 사진 받기에서 번호 골라 받기

상태: 완료
담당: Claude
검토: 생략

## 목표
VR 사진은 촬영할 때 고른 캐릭터 번호로 저장된다. 지금은 색칠 앱 [내 사진 받기]가 그 PC의 자리 번호 사진만 보여 준다. 그래서 다른 학생의 캐릭터로 플레이한 학생은 자기가 찍은 사진을 받을 수 없다.
색칠 앱 사진 창에서 이번 조에 사진이 있는 번호를 고를 수 있게 한다. 학생은 VR에서 플레이한 번호를 눌러 그 번호의 사진 QR을 받는다.

사용자 결정 (2026-12-15): VR 사진에는 실제 얼굴이 없고 아바타와 별명만 나온다. 그러므로 승인된 학생 PC에서 같은 조의 다른 번호 사진을 여는 것을 허용한다. [041](041-paint-photo-qr.md)의 "자리 번호 사진만" 제한은 이 범위에서 푼다. PC 등록·관제 승인은 그대로 둔다.

## 범위
- 수정할 파일:
  - `D:/Unity/3D_Paninting/Server/photo_sessions.py` — `PhotoSessions.station`
  - `D:/Unity/3D_Paninting/Server/main.py` — `POST /api/photos/station` 폼 필드
  - `D:/Unity/3D_Paninting/Server/tests/test_photos.py` — 테스트 추가
  - `D:/Unity/3D_Paninting/Assets/_Project/Scripts/UI/PhotoDialog.cs` — 번호 고르기 줄
  - `D:/Unity/3D_Paninting/Server/README.md`, PaintWorld `AGENTS.md` 서버 API 표의 `/api/photos/station` 설명
- 새로 만들 파일: 없음
- 건드리면 안 되는 것:
  - PC 등록·승인 흐름(`X-Photo-Station`, `stations`, `pending`)과 관제 [사진 카드] 화면
  - 종이 카드 열람 코드·`/photos/view`·`/api/photos/view`·`/photos/file`
  - 사진 업로드(`POST /api/photos`)와 VR `PhotoCamera`
  - [044 Quest 일괄 관리](044-quest-device-management.md) 범위(`QuestDeviceWindow`, `tools/deploy.ps1`)

## 재사용할 기존 코드
- `photo_sessions.py` — `PhotoSessions.station`: 승인 확인 뒤 `event["groups"][key]["cards"][number-1]`로 열람 코드를 고르고 `screen_qrs(code, port)`로 QR을 만든다. 고른 번호를 이 자리에 넣는다.
- `photos.py` — `PhotoStore.list()`·`list_for(n)`: 파일 이름이 `{NN}번_`으로 시작한다. 번호별 사진 수는 `list()` 한 번으로 센다.
- `PhotoDialog.cs` — `Request(show)`, `Notice`, `ReadQr`, `UIFactory`·`ui.Label`·`TextButton` 패턴(`PaintUI.cs`).
- VR `PhotoCamera`는 이미 전송 완료 때 "{조} {N}번 전송 완료"를 보여 준다. 학생이 플레이한 번호를 확인할 수 있으므로 VR은 고치지 않는다.

## 설계
- 서버 `POST /api/photos/station`
  - 폼 필드 `viewNumber: int | None = None`을 추가한다. 없으면 `studentId`와 같다(기존 색칠 앱과 호환).
  - `viewNumber`가 1~99 밖이면 400을 돌려준다.
  - 승인 확인은 지금처럼 `studentId`(자리)와 키로만 한다. `pending`·`conflict`·`closed`·`idle`·`approved` 응답은 바뀌지 않는다.
  - `ready`일 때 열람 코드와 사진 수는 `viewNumber` 기준으로 정한다.
  - `ready` 응답 필드:
    - `number`: 보여 주는 번호(= `viewNumber`)
    - `seat`: 자리 번호
    - `numbers`: 이번 조에서 사진이 1장 이상인 번호와 장수 `[{"number": 7, "count": 3}, ...]`, 번호 오름차순
    - `group`, `count`, `wifi`, `photo`: 지금과 같다
  - 사진 수 세기와 QR 만들기는 `self.lock` 밖에서 한다(지금 주석 유지).
- 색칠 앱 `PhotoDialog`
  - `selected` 필드: 창을 열 때마다 `config.Id`(자리 번호)로 되돌린다. 다음 학생이 앞 학생이 고른 번호를 보지 않게 하기 위해서다.
  - 요청에 `viewNumber = selected`를 넣는다. 응답 검사는 `reply.number != config.Id` 대신 `reply.number != selected`로 한다.
  - 제목 아래에 번호 버튼 줄을 둔다.
    - `numbers`의 번호에 자리 번호를 더해(없으면 0장) 보여 준다. 글자는 "7번 (3)", 자리 번호는 "7번 (3) 내 자리"처럼 표시한다.
    - 버튼은 한 줄에 최대 10개, 두 줄까지다. 넘치면 장수가 많은 순으로 20개만 보이고, 자리 번호는 늘 보인다.
    - 고른 번호는 강조한다. 누르면 `selected`를 바꾸고 바로 한 번 요청한다(5초 주기 기다리지 않음).
    - QR을 바꾸는 동안 이전 QR은 지운다(`ClearImages`). 다른 번호의 QR이 잠깐이라도 남지 않게 한다.
  - 안내 문구: "VR에서 플레이한 번호를 눌러 주세요." 사진이 0장인 번호를 고르면 "아직 이 번호로 찍은 사진이 없어요."
  - `numbers`가 없는 예전 서버 응답이면 번호 줄을 숨기고 지금처럼 자리 번호만 보여 준다.
- 수치: 버튼 높이 44, 글자 20. 버튼 줄은 QR 단계 영역과 겹치지 않게 패널 안에 배치한다(PaintUI 1920×1080 기준).

## 완료 조건
- [x] 서버 테스트 추가
  - `viewNumber` 생략 = 자리 번호
  - 다른 번호를 고르면 그 번호의 카드 코드와 장수
  - 범위 밖이면 400
  - 미승인 자리는 `viewNumber`와 상관없이 `pending`/`conflict`
  - `numbers`의 장수와 정렬
  - 전체 `uv run python -m pytest -q` 통과
- [x] 3D_Paninting 컴파일 오류 없음, EditMode 테스트 통과
- [ ] (QR·장수 전환은 Play 확인, 휴대폰으로 연 목록은 040) Play에서 다른 번호를 누르면 그 번호의 QR·장수로 바뀌고, 휴대폰에서 연 목록이 그 번호의 사진이다
- [x] 창을 닫았다 열면 자리 번호로 돌아온다

## 확인 절차
1. 임시 데이터 폴더로 서버를 띄운다(A PC 데이터 쓰지 않음). 관제 [사진 카드]에서 행사 발급 → 오전 촬영 → 이 PC 승인.
2. `POST /api/photos`로 번호 3·7에 사진을 몇 장 올린다(`sessionId`는 `/api/photos/session`).
3. 색칠 앱(자리 번호 3)을 Play → [내 사진 받기] → 번호 줄에 3·7이 보이는지, 7을 누르면 제목이 "오전 7번 · 내 사진 N장"으로 바뀌는지, 사진 QR을 열어 7번 사진만 나오는지 본다.
4. 닫았다 열어 3번으로 돌아오는지, 예전 응답(번호 줄 없음)에서도 깨지지 않는지 본다.
5. 실기(학생 PC·휴대폰)는 [040](040-event-release-check.md)에서 확인한다.

## 범위 밖 (참고)
- 캐릭터 없이 입장한 학생은 VR에서 사진을 찍을 수 없다("캐릭터를 먼저 선택해 주세요"). 이 지시서에서는 바꾸지 않는다.

## 결과 (2026-12-16 Claude)
- 서버: `PhotoSessions.station(..., view)` — 승인은 자리로, 카드 코드·장수는 `viewNumber`(없으면 자리, 1~99 밖 400). `ready`에 `seat`·`numbers` 추가. `번호없음_` 사진은 번호 목록에서 뺌. `tests/test_photos.py::test_station_view_number_picks_other_numbers_photos`, 전체 pytest 182개 통과.
- 색칠 앱 `PhotoDialog`: 패널 860×700 → 1000×820(제목 아래 번호 줄 두 줄 자리), 번호 버튼 높이 44·글자 20, 자리 번호 버튼은 넓게("1번 (1) 내 자리"), 흐름 배치로 한 줄 960 안·두 줄까지. 고르면 QR을 바로 지우고 즉시 요청, 그사이 도착한 이전 번호 응답은 버림. `seat`가 없는 예전 응답이면 번호 줄을 숨김. 보일 번호 고르기는 `PhotoDialog.VisibleNumbers` + EditMode `PhotoDialogTests` 3개(새 파일 — 지시서는 "새 파일 없음"이었지만 고르기 규칙 검사용으로 추가).
- Play 확인(임시 서버 127.0.0.1:8081, 임시 data, 자리 1, 사진 1번 1장·7번 3장·12번 1장): 번호 줄 1·7·12 표시 → 7번 누름 → "오전 7번" + QR 지움 → "오전 7번 · 내 사진 3장" + 새 QR → 닫았다 열면 1번으로. 캡처 `3D_Paninting/Library/Captures045/`. 휴대폰으로 QR을 연 확인은 040.
