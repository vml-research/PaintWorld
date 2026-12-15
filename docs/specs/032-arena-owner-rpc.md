# 032 — 경기장 입력 소유자 확인

상태: 완료
담당: Codex
검토: 생략

## 목표
[028 검토 보고서](../reviews/028-codex-review.md) · F6

세 가지 경기장 플레이 입력을 보낸 사람이 해당 플레이어의 소유자인지 서버에서 일관되게 확인한다.

## 범위
- 수정 — `Assets/_Project/Scripts/Paint/PlayerPaintGun.cs` 한 파일.
- 신규 파일 없음. 공용 오브젝트 요청과 서버의 결과 전파, 밸런스, 씬·프리팹은 유지한다.

## 재사용할 기존 코드
- `PlayerPaintGun.Special.cs`의 `StartSpecialRpc`와 `PaintPlayerState.RequestColorRpc`의 발신자 비교, 기존 `ServerCanAct`를 참조한다.

## 설계
- `FireRpc`, `SwingRpc`, `WipeRpc`의 호출 권한을 설치된 NGO의 `InvokePermission = RpcInvokePermission.Owner`로 명시한다. 같은 방식으로 설정할 수 없는 경우 세 메서드 모두 기존 `RpcParams.Receive.SenderClientId`와 `OwnerClientId` 비교를 쓴다.
- 권한 판정은 상태 변경·적립·효과 전파 전에 끝낸다. 기존 값 검증은 유지하고 공용 `RaceRecords.SubmitRpc`와 `TurfManager.RequestHistoryRpc`는 수정하지 않는다.

## 완료 조건
- [x] 컴파일 오류가 없고 세 입력 모두 동일한 소유권 조건을 가진다.
- [x] 정상 소유자와 재접속한 소유자의 입력은 처리하고 다른 소유자의 상태에 부당한 변경이 없다.

## 확인 절차
1. PaintWorld에서 `refresh_unity` → `read_console`(Error)로 확인하고 에디터 Host와 같은 변경을 포함한 Windows 클라이언트 1대로 검증한다.
2. 두 플레이어가 번갈아 세 동작을 실행한다. 정상 입력에 대한 거부 로그와 다른 플레이어의 잉크·동작 상태를 확인한다.
3. 로컬 테스트에서 발신자와 소유자 일치·불일치 조건을 대조한다. 전용 서버 모드에서도 소유자 입력을 확인하고 검증한 범위를 남긴다.

## 확인 결과 (2026-12-14)
- Unity MCP 컴파일 오류 0건. NGO 런타임 권한 테이블에서 PlayerPaintGun의 Owner 핸들러 3개 확인.
- World 직행 Windows 검증 빌드와 에디터 Host에서 자동 입력으로 각 소유자의 세 동작 처리 시각과 잉크 변화 확인. 라운드 대기 중에는 기존 제한이 작동해 Host는 자유 모드에서 재확인했다.
- Windows 클라이언트 종료 후 재실행(소유자 1 → 2)해 세 동작 정상 처리. Host에서 타인 객체로 세 호출을 시도하면 모두 NGO가 “This RPC can only be sent by its owner.”로 송신 전에 거부했다. 양쪽 잉크·처리 시각 불변. 수신 측은 설치된 NGO의 발신자 비교 코드와 등록 권한을 대조했다.
- 임시 입력 코드를 제거한 에디터 Server(IsServer=true, IsClient=false)에서도 Windows 소유자의 세 처리 시각이 모두 갱신됐다. 캐릭터 HTTP는 연결하지 않았다. Quest 실기와 네트워크 단절 후 자동 재접속은 미검증.
