# 12/18 2차 행사 남은 일

2026-11-25 작성. 다 하면 체크한다. 지시서 진행은 `docs/BOARD.md`가 기준이다.

## 1. 지시서 (2026-12-14 결정 순서: 023 → 027 → 021 → 022 → 024 → 025(사용자가 추가 예정, 024에서 자리 남김))
- [x] 019 기본 장식 추가 — 2026-11-25 완료 (총 16개, 아이콘 포함)
- [x] 020 광장 거울 여러 개 — 가까운 거울 하나만 반사, Quest 확인은 리허설에서 진행
- [x] 021 사진 QR로 휴대폰 받기 — 2026-12-14 구현 (미커밋). A PC에서 서버 갱신 뒤 `uv sync`(segno) 필요
- [x] 022 학생 PC에서 게임 플레이 — 2026-12-14 구현 (미커밋). 학교망 실제 접속은 포트포워딩 뒤 사용자가 확인
- [x] 023 물감 게임 라운드 — 2026-12-14 구현 (미커밋)
- [x] 024 장애물 레이스 + 구역 일반화 — 미커밋, Quest 72fps·멀미 체감은 사용자
- [ ] 025 공포 미로 (AI 귀신) — 추가 예정(2026-12-14), 024가 포털·구역·좌표 자리를 남긴다
- [x] 027 광장 거울 한 줄 + 거울마다 캐릭터 패널 — 2026-12-14 구현 (미커밋)
- [x] 026 장식 포인트 예산제 + 플레이 포인트 — 2026-11-29 구현·커밋. 최종 배포 zip에 새 `Contract/item_ids.json`·캐릭터 서버 코드(`points.py` 등)·색칠 앱 재빌드·게임 서버 재빌드 필요

## 2. 019 후속
- [x] 두 저장소 커밋 — 2026-11-29 (3D_Paninting 브랜치 `feature/builtin-accessories-019`, main 병합 필요) (PaintWorld: AGENTS.md·BOARD·지시서 / 3D_Paninting: 공유 패키지·Contract·`PaintUI.cs`)
- [ ] A PC 서버의 `Contract/item_ids.json`을 새 것(16개)으로 교체한다 — 바꾸기 전에는 서버가 새 장식을 버린다. 최종 업데이트 zip에 넣는다.
- [ ] 3D_Paninting `ProjectSettings.asset`의 `preloadedAssets`(Input System, 빌드가 자동 추가)를 커밋할지 되돌릴지 정한다
- [ ] 학생 PC의 색칠 앱을 새 빌드로 바꾼다 (`/download` 또는 업데이트 zip)

## 3. 사용자가 할 일 (현장·장비)
- [ ] ASUS 공유기 포트포워딩에 UDP 7777 → `192.168.50.100:7777` 추가 (022)
- [ ] 학생 PC 1대에서 학교망 → `10.50.119.78:7777` 게임 접속 확인 — 막히면 022는 못 한다
- [ ] ASUS WAN `10.50.119.78` 고정 요청 (11-18부터 남은 일)
- [ ] 학생 PC 20대의 색칠 앱 `serverUrl` 확인 (11-18부터 남은 일)
- [ ] A PC 환경 변수 `EVENT_WIFI_SSID`·`EVENT_WIFI_PASSWORD`·`EVENT_PUBLIC_HOST=192.168.50.100:8081` 설정 (021, 값은 문서에 쓰지 않음) + 서버 갱신 뒤 `uv sync`
- [ ] 사진 QR 카드 인쇄 (021, `/photos/cards`)

## 4. 최종 배포 (지시서를 다 한 뒤)
- [ ] Quest APK 재빌드(릴리스 키) → 모든 Quest 설치 (`Tools/Build/Quest Devices`)
- [ ] 게임 서버 빌드 (`Tools/Build/Build Server (Windows)`)
- [ ] Windows 클라이언트 빌드 + `GameClient_{n}.zip` 배포 확인 (022)
- [ ] 색칠 앱 빌드 (`3D_Paninting` `Tools/Build/Paint App (Windows)`)
- [ ] `Builds/Dist/PaintWorldServer_update.zip`(게임 서버 + 캐릭터 서버 코드 + `Contract/item_ids.json` + 색칠 앱 + Windows 클라이언트, `data/` 제외) → A PC에 덮어쓰기 (`docs/server-pc-setup.md`)

## 5. 리허설 (행사 전)
- [ ] 학생 PC 1대로 게임 접속, 경기장·레이스·미로 한 바퀴
- [ ] 휴대폰으로 카드 QR 두 개 → 사진 저장까지 (안드로이드·아이폰 각 1대)
- [ ] Quest 여러 대 동시 접속, 72fps 확인 (거울 5개·미로 손전등·안개)
- [ ] 광장 거울 줄: Quest에서 거울 높이(0.4~1.6 m)·패널(1.85~2.65 m) 누르기 편한지
- [ ] Quest 두 대가 다른 거울 앞에서 각각 자기 모습을 보는지와 양쪽 눈의 거울 전환 확인
- [ ] 레이스 멀미 체감, 미로 어둠 정도·소리 크기
- [ ] 새 장식을 붙인 캐릭터를 색칠 앱 → A PC 서버 → Quest까지 보내 보기
