# 016 — 허브 축소 · 트램폴린 삭제 · 마을(숲속 마을 + 포토존) · 손 카메라 사진

상태: 완료
담당: Claude
검토: 생략

## 목표
허브 월드를 작게 모으고(트램폴린 삭제), 숲속 마을과 포토존을 광장 동쪽 한 마을로 합친다.
광장(허브) 어디서든 주로 쓰는 손에 카메라를 꺼내 사진을 찍고, 사진은 캐릭터 서버 PC에 모인다.

## 사용자 결정 (2026-11-16)
- 축소 대상: 허브 월드 전체(땅·울타리 경계). 가운데 돌 광장 26×26 m는 그대로.
- 남길 구역: 정원 공원, 캐릭터 전시관, 호수+다리, 아레나 입구 포털. 트램폴린 삭제. 포토존 + 숲속 마을 → 새 마을.
- 사진: 손 카메라 + 미리보기 화면(셀카 전환), 캐릭터 서버에 업로드.

## 범위
- 수정: `Assets/Editor/WorldBuilder.cs`, `Assets/_Project/Scripts/Debug/DebugTeleports.cs`, `Assets/_Project/Scripts/Debug/LogShipper.cs`(기기 이름 공개),
  `Assets/_Project/Scripts/Character/CharacterAppearance.cs`(숨김 상태 공개), `Assets/_Project/Scripts/Player/ControlSettings.cs`(그립 축),
  `Assets/Editor/ServerControlWindow.cs`(사진 폴더 열기), `World.unity`(빌더 재생성)
- 새 파일: `Assets/_Project/Scripts/Player/PhotoCamera.cs`
- 페인팅 툴 저장소: `3D_Paninting/Server/main.py`, `Server/photos.py`, `Server/tests/test_photos.py`, `Server/README.md`
- 건드리지 않음: 아레나 방, 공유 패키지, 규약(CONTRACT.md — 사진은 캐릭터 규약과 무관)

## 설계
### 월드 배치
- 땅: x −70~70, z −60~105 → x −42~68, z −58~76 (Terrain 해상도는 그대로라 더 촘촘해짐).
- 트램폴린(`BuildTrampolinePark`, `BuildTrampolineFence`) 삭제. `JumpPad` 코드는 남김.
- 마을: 광장 동쪽 출구 길 끝, 중심 (33, 0). 옛 숲속 마을 배치를 원점에 지은 뒤 루트를 180° 돌려 입구가 서쪽(광장)을 보게 옮긴다.
  옛 포토존(액자·꽃벽·발자국·왕좌·깃발·꽃 아치)은 `BuildPhotoSpot`으로 묶어 마을 안 한 곳에 둔다.
- 남쪽 가로 길(z −28, 포토존 쪽)은 전시관까지만. 안내판 문구 갱신, 숲속 마을 서쪽 길·안내판 삭제.
- `NatureKeepOut`, 디버그 순간이동(트램폴린·포토존·숲속 마을 → 마을·포토존(마을)) 갱신.

### 사진 (`PhotoCamera`, OVRCameraRig에 빌더가 붙임, 네트워크 없음)
- 광장 구역(`WorldZones.Current == 0`)에서만. 아레나 방에 들어가면 넣는다.
- VR: 주로 쓰는 손 A/X = 꺼내기/넣기, 그 손 트리거 = 찰칵, 그 손 그립 = 셀카 전환. 데스크톱: P 꺼내기, 왼쪽 클릭 찰칵, V 셀카.
- 손 위 작은 카메라(몸통 + 렌즈 + 뒤쪽 화면). 화면 = 미리보기 RenderTexture 320×240(두 프레임에 한 번 렌더, 셀카는 좌우 반전 표시).
- 셀카: 렌즈가 사용자 쪽. 내 아바타는 평소 숨김이라, 사진 카메라가 그릴 때만 `beginCameraRendering`/`endCameraRendering`에서 잠깐 보이게.
- 찰칵: 1280×960 RT(MSAA 4)로 한 프레임 렌더 → `AsyncGPUReadback` → 스레드에서 JPG(품질 85) → POST `/api/photos`. 화면 0.8초 정지 + 흰 번쩍임 + 셔터음(합성) + 진동.
- 업로드 실패는 메모리에 최대 10장 보관, 10초마다 재시도. 화면 아래 글자로 "보냈어요"/"다시 보내는 중".

### 서버 (`3D_Paninting/Server`)
- POST `/api/photos` multipart: `file`(JPEG, 4 MB 이하, FFD8FF 시작), `device`(로그와 같은 형식), `characterId`(정수, 없으면 −1).
  `data/photos/{id:02d}번_{YYYYMMDD-HHMMSS}_{device}.jpg`(번호 없으면 `번호없음_…`) 저장, `{ok, file}`.
- GET `/api/photos` → `{photos: [이름…]}` (최신 먼저). Server Control 창 "사진 폴더 열기".

## 완료 조건
- [x] 컴파일 오류 없음, World 재생성
- [x] 서버 테스트 통과 (113개)
- [x] 에디터 Play: 카메라 꺼내기·찰칵·셀카·업로드 파일 확인, 마을·포토존 모습 확인
