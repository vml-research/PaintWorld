# 059 — 캐릭터 미리보기 사진과 타이틀 로고 "Paint World"

상태: 완료
담당: Claude
검토: 생략

## 목표
타이틀 캐릭터 목록과 광장 캐릭터 패널(이전·지금·다음)에서 이름과 함께 캐릭터 모습을 보여 준다. 타이틀 로고를 "PAINT SURVIVOR"에서 "PAINT WORLD"로 바꾼다.

사용자 결정 (2026-12-16):
- 미리보기 사진은 색칠 앱이 보낼 때 함께 올린다. Quest가 캐릭터를 전부 받아 직접 찍지 않는다(네트워크·메모리·VR 끊김 때문).
- 로고는 지금 로고를 참고해 AI 이미지 생성으로 다시 그린다.

## 범위
- 3D_Paninting
  - `Server/main.py`(`POST /api/character`의 `preview` 파일, `GET /characters/{id}/preview.png`), `Server/storage.py`(`{version}.preview.png` 저장·정리, 목록의 `preview`), 테스트
  - `Contract/CONTRACT.md` 미리보기 절
  - 색칠 앱 `Net/TextureUploader.cs`(`preview` 파트), `App/PaintSession.cs`, `UI/PaintUI.cs`(앞모습 사진을 PNG로)
- PaintWorld
  - `Character/CharacterService.cs`(`CharacterSummary.preview`, 미리보기 캐시), `Title/TitleMenu.cs`(목록 버튼에 사진), `World/CharacterSelectPanel.cs`(가운데·양옆 카드에 사진)
  - `Art/Title/TitleLogo.png` 교체(같은 경로·가져오기 설정 유지)
- 건드리지 않음: 규약 JSON 형식·공유 패키지, 씬 파일(사진 칸은 실행 중에 만든다), 네트워크 동기화

## 설계
- 업로드: 색칠 앱이 완료 창을 열 때 찍는 앞모습(488×540)을 244×270 PNG로 줄여 multipart `preview`로 함께 보낸다. 선택 항목이다.
- 서버: PNG이고 가로·세로 512 이하, 512 KB 이하일 때만 `characters/{id}/{version}.preview.png`로 저장한다. 아니면 버리고 경고 `BadPreview`를 단다(업로드는 성공). 목록·업로드 응답의 `preview` = `/characters/{id}/preview.png?v={version}` 또는 `null`.
- VR: `CharacterService.LoadPreview(summary, onDone)`는 id별로 최신 버전 사진 1장을 캐시한다. 비압축 RGBA 약 260 KB × 최대 20명 ≈ 5 MB이고, 버전이 오르면 예전 사진을 Destroy한다. 사진이 없거나 실패하면 빈 칸(회색)을 보인다.
- 타이틀 버튼(320×165)은 왼쪽에 사진, 오른쪽에 "7번 / 별명"을 둔다. 광장 가운데 카드는 위쪽에 큰 사진, 아래에 "7번 민수 · 1/20"을 둔다. 양옆 카드는 사진과 "◀ 7번 / 이름"이다.
- 성능: 사진은 기기마다 캐릭터당 1번만 받는다(약 20~60 KB). 광장 패널 5개는 같은 캐시를 함께 쓴다. 3D 모델을 더 그리지 않는다.

## 완료 조건
- [x] 서버 테스트(사진 저장·버전 정리·잘못된 사진 경고·없을 때 null), 전체 pytest 통과
- [x] 두 Unity 프로젝트 컴파일 오류 없음, EditMode 테스트 통과
- [x] 임시 서버로 색칠 앱 업로드 → 목록에 `preview` → 타이틀·광장에서 사진이 보인다
- [x] 로고 교체

## 확인 절차
1. `3D_Paninting/Server`에서 `uv run pytest`.
2. 임시 서버(빈 data)에 색칠 앱 Play로 1번을 올리고 사진 응답을 확인한다.
3. PaintWorld에서 Title 씬을 Play해 목록 사진을 보고, World로 들어가 광장 패널에서 이전·다음을 넘기며 본다.

## 결과 (2026-12-17, Claude)
- 서버: `preview` 파일 저장(`{version}.preview.png`, 예전 버전과 함께 정리), 목록·응답 `preview`, `GET /characters/{id}/preview.png`, 잘못된 사진은 버리고 `BadPreview` 경고. 전체 pytest 184 통과.
- 색칠 앱: `PaintUI.EncodeFrontPreview()`(앞모습 488×540 → 244×270 PNG, 약 13 KB)를 `TextureUploader.Upload`의 `preview`로 보냄.
- VR: `CharacterService.LoadPreview` 캐시(id별 최신 1장, 실패하면 다음 요청에서 다시), 타이틀 버튼 왼쪽 사진, 광장 패널 가운데 큰 사진 + 양옆 이전·다음 사진. PaintWorld EditMode 38 통과.
- 로고: sprite-gen(codex)으로 지금 로고를 참고해 "PAINT / WORLD"로 다시 그려 같은 크기(1579×941)·같은 meta로 교체. Title Play 캡처 `Library/Captures059/title_logo_new.png`.
- 임시 서버로 색칠 앱 업로드 → 타이틀 목록 사진 → 광장 가운데·옆 카드 사진(새 버전 자동 반영) 확인. 캡처 `Library/Captures059`.
- 다르게 한 점: 없음.
- 남은 것: 이미 올린 캐릭터는 사진이 없다(다시 보내면 생김). 059는 서버·색칠 앱·Quest APK·Windows 클라이언트 모두 바뀌어 040 최종 빌드를 다시 해야 한다. Quest 실기에서 사진 칸 확인 못 함.
