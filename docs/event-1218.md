# 12/18 2차 행사 남은 일

2026-11-25 작성. 다 하면 체크한다. 지시서 진행은 `docs/BOARD.md`가 기준이다.

## 1. 지시서 (2026-12-14 결정 순서: 023 → 027 → 021 → 022 → 024 → 025(사용자가 추가 예정, 024에서 자리 남김), 028은 Codex 검토)
- [x] 019 기본 장식 추가 — 2026-11-25 완료 (총 16개, 아이콘 포함)
- [x] 020 광장 거울 여러 개 — 가까운 거울 하나만 반사, Quest 확인은 리허설에서 진행
- [x] 021 사진 QR로 휴대폰 받기 — 2026-12-14 구현·커밋. A PC에서 서버 갱신 뒤 `uv sync`(segno) 필요
- [x] 022 학생 PC에서 게임 플레이 — 2026-12-14 구현·커밋. 학교망 실제 접속은 포트포워딩 뒤 사용자가 확인
- [x] 023 물감 게임 라운드 — 2026-12-14 구현·커밋
- [x] 024 구역 일반화(레이스는 056에서 미로 함정으로 통합) — 2026-12-14 구현·커밋, Quest 72fps·멀미 체감은 사용자
- [x] 025 공포 미로 (AI 귀신) — 2026-12-14 구현, 에디터 확인. Quest 어둠·72fps·소리는 리허설에서 확인
- [x] 027 광장 거울 한 줄 + 거울마다 캐릭터 패널 — 2026-12-14 구현·커밋
- [x] 028 기획·구현 전체 검토 (Codex) — [보고서](reviews/028-codex-review.md) 작성, 필수·권장 16건을 후속 지시서로 분리
- [ ] [029~040 개선·배포 검증](specs/028-codex-design-code-review.md#후속-지시서) — 순서·진행 상태는 [현황판](BOARD.md) "대기" 참조
- [x] 026 장식 포인트 예산제 + 플레이 포인트 — 2026-11-29 구현·커밋. 최종 배포 zip에 새 `Contract/item_ids.json`·캐릭터 서버 코드(`points.py` 등)·색칠 앱 재빌드·게임 서버 재빌드 필요

## 2. 019 후속
- [x] 두 저장소 커밋 — 2026-11-29 (3D_Paninting 브랜치 `feature/builtin-accessories-019` → 2026-12-14 `main`에 fast-forward 병합·푸시) (PaintWorld: AGENTS.md·BOARD·지시서 / 3D_Paninting: 공유 패키지·Contract·`PaintUI.cs`)
- [ ] A PC 서버의 `Contract/item_ids.json`을 새 것(16개)으로 교체한다 — 바꾸기 전에는 서버가 새 장식을 버린다. 최종 업데이트 zip에 넣는다.
- [ ] 3D_Paninting `ProjectSettings.asset`의 `preloadedAssets`(Input System, 빌드가 자동 추가)를 커밋할지 되돌릴지 정한다
- [ ] 학생 PC의 색칠 앱을 새 빌드로 바꾼다 (`/download` 또는 업데이트 zip)

## 3. 사용자가 할 일 (현장·장비)
- [ ] 공유기 순서 (2026-12-15 기준, 확정 전): 지금 ASUS는 개발 PC 쪽(개발 PC `192.168.50.31`), 행사장은 ipTIME. Quest 배포·설정 대조를 개발 PC ASUS 망에서 끝낸 뒤 ASUS를 행사장으로 옮긴다. Quest는 ASUS Wi-Fi를 이미 기억하므로 행사장 Wi-Fi 등록이 따로 필요 없다.
- [ ] ASUS를 옮긴 뒤 A PC가 `192.168.50.100`인지(수동 할당 또는 예약), ASUS WAN 주소, 포트포워딩 TCP 8081·UDP 7777, AP 격리 OFF를 확인한다. WAN 주소가 `10.50.119.78`이 아니면 학생 PC 색칠 앱·게임 zip을 그 주소로 다시 받는다(`색칠앱_시작.bat` 갱신은 기존 `config.json`을 유지한다).
- [ ] ASUS를 옮긴 뒤 개발 PC의 망(인터넷·Tailscale)이 살아 있는지 확인한다 — AI 작업기가 Tailscale로 A PC와 이어진다.
- [ ] ASUS 공유기 포트포워딩에 UDP 7777 → `192.168.50.100:7777` 추가 (022)
- [ ] 학생 PC 1대에서 학교망 → `10.50.119.78:7777` 게임 접속 확인 — 막히면 022는 못 한다
- [ ] ASUS WAN `10.50.119.78` 고정 요청 (11-18부터 남은 일)
- [ ] 학생 PC 20대의 색칠 앱 `serverUrl` 확인 (11-18부터 남은 일)
- [ ] A PC 환경 변수 `EVENT_WIFI_SSID`·`EVENT_WIFI_PASSWORD`·`EVENT_PUBLIC_HOST=192.168.50.100:8081` 설정 (021, 값은 문서에 쓰지 않음) + 서버 갱신 뒤 `uv sync`
- [ ] 관제 PC [사진 카드]에서 행사 발급 → 학생 색칠 앱 20대 실행 → [새로고침] 후 자리 대조·일괄 승인. [운영 순서](server-pc-setup.md#행사-사진-qr-운영-031041) 확인. QR 공유 금지 안내, 인쇄 선택
- [ ] 오전 촬영 시작 → 색칠 앱 [내 사진 받기]로 수령 → 교대 전 촬영 중지 → 기기별 미전송 0장 확인 → 카메라 닫기·기기 세션 종료 → 오후 촬영 시작 후 카메라 다시 열기
- [ ] 오후 화면 QR 수령 → 촬영 중지 후 양쪽 조 전송·수령 완료 확인 → [수령 종료]로 모든 QR 만료

## 4. 최종 배포 (지시서를 다 한 뒤)
순서·명령·검사는 [`docs/release.md`](release.md). 런처(042)를 이번 행사에 쓸지 먼저 정한다.
- [x] Quest APK 재빌드(릴리스 키) — 2026-12-16 17:41, 서명 인증서 = 키스토어 `08c74b10…7ec9`, APK 안 config `192.168.50.100:7777/8081`, sha256 `8d0af0f0c6d31e93…`
- [ ] 모든 Quest에 설치 (`Tools/Build/Quest Devices`, config 칸 비움)
- [x] 게임 서버 빌드 (`Tools/Build/Build Server (Windows)`) — 2026-12-16 17:30
- [x] Windows 클라이언트 빌드 + `GameClient_{n}.zip` 배포 확인 (022) — 17:34, 푼 업데이트 zip의 임시 서버(8091)에서 `GameClient_7.zip` 받아 실행 → 같은 빌드 게임 서버 접속·캐릭터 7 장식 표시 확인
- [x] 색칠 앱 빌드 (`3D_Paninting` `Tools/Build/Paint App (Windows)`) — 17:37, `PaintApp_7.zip` 받기·config(studentId 07, 접속 주소) 확인
- [x] 업데이트 zip `Builds/Dist/PaintWorldServer_update_20261216-1742.zip`(233 MB, PaintWorld `6d84846+`·3D_Paninting `e1d8d11+`, sha256 `d4c339613b3f08cf…`) — 필수 파일 있음·data/.venv/로그/키 없음·장식 29개·기본 100·스캔 50 확인. 예전 zip은 `PaintWorldServer_update_1120.zip`, 예전 APK는 `app-20261216-1605.apk`로 보관
- [ ] 업데이트 zip → A PC (`tools/push_server_update.ps1`로 Taildrop 또는 USB) → 덮어쓰기·`uv sync`·`launcher_release.py publish` (`docs/release.md` 3단계)

## 5. 리허설 (행사 전)
- [ ] 학생 PC 1대로 게임 접속, 경기장·미로 한 바퀴
- [ ] 학생 PC [내 사진 받기] → ① Wi-Fi → ② 사진 저장·ZIP 확인 (안드로이드·아이폰 각 1대). 오전 7·8번, 오후 7번 분리와 재시작·종료 결과를 040에 기록
- [ ] Quest 여러 대 동시 접속, 72fps 확인 (거울 5개·미로 손전등·안개)
- [ ] 광장 거울 줄: Quest에서 거울 높이(0.4~1.6 m)·패널(1.85~2.65 m) 누르기 편한지
- [ ] Quest 두 대가 다른 거울 앞에서 각각 자기 모습을 보는지와 양쪽 눈의 거울 전환 확인
- [ ] 미로 함정 복귀·형광등 멈춤·목표 판·소요 시간, 미로 어둠 정도·소리 크기
- [ ] 새 장식을 붙인 캐릭터를 색칠 앱 → A PC 서버 → Quest까지 보내 보기
