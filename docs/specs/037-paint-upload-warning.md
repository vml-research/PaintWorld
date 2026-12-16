# 037 — 색칠 앱의 장식 누락 안내

상태: 완료
담당: Claude
검토: 생략

## 목표
[028 검토 보고서](../reviews/028-codex-review.md) · R8

캐릭터 전송은 성공했지만 장식이 일부 빠지면 학생이 PC에서 바로 원인과 다음 행동을 확인할 수 있게 한다.

## 범위
- 수정 — `D:/Unity/3D_Paninting/Assets/_Project/Scripts/`의 `Net/TextureUploader.cs`, `App/PaintSession.cs`, `UI/SubmitDialog.cs`.
- 신규 — `Assets/_Project/Tests/Editor/TextureUploaderTests.cs`와 Unity 생성 메타 파일. 서버 응답·공유 패키지·규약·그림 백업 형식은 유지한다.

## 재사용할 기존 코드
- `TextureUploader.Result`, `PaintSession.Submit`, `SubmitDialog.ShowSuccess/ShowFailure`를 확장한다. 서버가 돌려주는 `accessories`는 저장한 개수이고 `warnings`에는 항목별 `code`가 있다.

## 설계
- 전송한 장식 수를 요청 시점에 기록한다. 성공 JSON의 실제 장식 수와 경고 코드를 파싱해 `Result`에 담는다. 누락 수는 전송 수와 저장 수의 차이로 계산한다. 경고 수가 빠진 장식 수와 같다고 가정하지 않는다.
- 정상 성공은 기존 자동 닫기를 유지한다. 일부 누락은 ‘그림은 보냈어요. 장식 1개가 빠졌어요’처럼 표시하고 학생이 직접 닫을 때까지 남긴다. `OverBudget`이면 예산 확인과 장식 줄이기, 미등록 장식이면 다른 장식 선택 또는 선생님 도움을 안내한다.
- 이전 서버의 누락 필드·파싱 실패는 개수를 지어내지 말고 확인이 어렵다고 안내한다. 성공 요청을 자동 재전송하지 않는다. 배치한 장식·그림은 그대로 두고, 기존 4xx 거절과 네트워크 재시도·백업 처리를 보존한다.

## 완료 조건
- [x] 정상 성공·예산 초과·등록 누락·복합 경고·이전 응답을 테스트한다. 컴파일 오류가 없고 EditMode 테스트가 통과한다.
- [ ] (창 배치만 Play 확인, 실제 업로드 → 장식 고쳐 재전송은 040) 부분 성공을 확인하고 학생이 그림을 유지한 채 장식을 변경해 다시 보낼 수 있다.

## 확인 절차
1. 3D_Paninting 에디터에서 `refresh_unity` → `read_console`(Error) 확인 후 EditMode 테스트와 Play 검증을 실행한다.
2. 임시 서버에서 예산 초과와 장식 목록 불일치 응답을 준비한다. 제출 직전과 응답 직후의 개수, 경고 문구, 닫기와 재전송을 비교한다.
3. 정상 응답의 자동 닫기, 4xx, 서버 미응답, 로컬 백업을 확인한다. 실제 A PC 데이터는 쓰지 않는다.

## 결과 (2026-12-16 Claude)
- `TextureUploader.ParseSuccess`: 성공 응답의 `accessories`(저장 수)와 `warnings[].code`를 `Result.Saved`·`WarningCodes`로. 보낸 수는 요청 때 `Sent`로 기록, 누락 = 보낸 수 − 저장 수(경고 수와 무관). 필드가 없거나 JSON을 못 읽으면 `Saved = -1` → "확인하지 못했어요".
- `TextureUploader.MissingNote`: 빠짐 없으면 null(기존 자동 닫기). `OverBudget` → 코인 확인·장식 줄이기, `UnknownItem`·`UnknownScan`·`BadScanFile` → 다른 장식·선생님, `TooMany*` → 개수 한도, 그 밖 → 바꿔 다시 보내기.
- `SubmitDialog.ShowPartialSuccess`: 제목 "그림은 보냈어요", 빨간 안내 3줄(별명 칸 자리를 씀, 별명 값은 유지), 자동으로 닫지 않음, [더 칠하기]로 닫고 장식을 고쳐 다시 보내거나 [다시 보내기].
- 확인: EditMode 112/112(`TextureUploaderTests` 11개: 정상·예산 초과·등록 누락·복합·몸 경고만·예전/깨진 응답·장식 0개). Play에서 `ShowPartialSuccess`를 직접 불러 안내 4줄(이유 3개)이 창 안에 줄바꿈돼 들어가는 것을 캡처로 확인(처음엔 한 줄로 넘쳐 Wrap·글자 20으로 고침). 실제 서버 업로드 → [더 칠하기] → 장식 고쳐 재전송은 못 봄 → 040.
