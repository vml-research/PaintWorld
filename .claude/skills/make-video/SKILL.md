---
name: make-video
description: 중학생용 설명 영상(TTS 내레이션)을 만들거나 고친다 — 대사 수정, TTS 재생성, Unity Play 화면 녹화, 그림 재렌더, ffmpeg 조립. "영상 만들어", "영상 다시 조립", "S3-4 녹화해", "대사 바꿔" 요청에 쓴다.
---

# 설명 영상 만들기

절차·명령은 `docs/video/README.md`에 있다. 먼저 읽고 그대로 따른다.

1. 현황판(`docs/BOARD.md`) "진행 중"에 한 줄 (Unity 녹화면 "Unity 사용 중").
2. 대사를 바꾸면 `docs/video/tts_script.txt`와 Claude Docs 문서 "직업체험 VR 설명 영상 — 제작·검수"의 대본 표를 같이 고친다. 조작법·기능 설명은 코드(`ControlSettings` 등)와 대조한다.
3. 녹화가 필요한 장면은 Unity MCP로 찍어 `Builds/Video/clips/S{장면}.mp4`에 둔다. 실사·Quest 화면은 사람에게 부탁한다.
4. `uv run tools/video/make_video.py` (바뀐 장면만이면 `--only`)로 조립한다. ffmpeg가 PATH에 없으면 PowerShell에서 `$env:Path = [Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [Environment]::GetEnvironmentVariable("Path","User")` 후 실행.
5. 확인: 결과에서 바뀐 장면 프레임을 `ffmpeg -ss <초> -frames:v 1`로 뽑아 Read로 본다 (자막 겹침·잘림·화면 내용). 출력 표의 "화면" 열에 `placeholder`가 남은 장면을 끝 보고에 적는다.
6. 끝 보고: 영상 길이, 바뀐 장면, 남은 placeholder, 확인 못 한 것.

모델: 조립·TTS·자막 수정은 Sonnet이면 충분하다. MCP로 장면을 연출해 녹화하거나 프레임을 보고 검수할 때는 Opus를 쓴다.
