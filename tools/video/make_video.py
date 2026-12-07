# /// script
# requires-python = ">=3.12"
# dependencies = ["edge-tts==7.2.3"]
# ///
"""설명 영상 조립: docs/video/tts_script.txt → TTS(edge-tts) → 장면별 영상 → Builds/Video/설명영상.mp4

장면 화면 우선순위: Builds/Video/clips/S{장면}.(mp4|mov|png|jpg) > 그림(FIGURES) > '촬영 필요' 자리 화면.
실행: uv run tools/video/make_video.py   (ffmpeg·ffprobe가 PATH에 있어야 함)
"""
import argparse
import asyncio
import hashlib
import re
import shutil
import subprocess
import sys
from pathlib import Path

import edge_tts

ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "docs/video/tts_script.txt"
OUT = ROOT / "Builds/Video"
CLIPS = OUT / "clips"
FIGURES = {
    "S1-1": ROOT / "docs/video/fig_a_system.png",
    "S3-3": ROOT / "docs/video/fig_b_controller.png",
    "S3-5": ROOT / "docs/video/fig_c_map.png",
    "S1-8": ROOT / "docs/video/fig_d_jobs.png",
}
LEAD, TAIL = 0.25, 0.6  # 대사 앞뒤 여백(초)
FONT = "C\\:/Windows/Fonts/malgunbd.ttf"  # ffmpeg drawtext용 (콜론 이스케이프)
SUB_TEXT = {"브이알": "VR", "애드 컴포넌트": "Add Component"}  # 읽는 말 → 자막 표기
SUB_STYLE = "FontName=Malgun Gothic,FontSize=18,Bold=1,BorderStyle=3,Outline=1,Shadow=0,OutlineColour=&H60000000,MarginV=16"


def parse_script(text: str) -> list[tuple[str, str]]:
    scenes = re.findall(r"^\[(S[\d-]+)\]\s*\n(.*?)(?=^\[S|\Z)", text, re.S | re.M)
    return [(sid, " ".join(body.split())) for sid, body in scenes]


def probe_duration(path: Path) -> float:
    out = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(path)],
                         capture_output=True, text=True, check=True).stdout
    return float(out.strip())


def srt_time(t: float) -> str:
    ms = round(t * 1000)
    return f"{ms // 3600000:02}:{ms // 60000 % 60:02}:{ms // 1000 % 60:02},{ms % 1000:03}"


def subtitle_cues(text: str, start: float, length: float) -> list[tuple[float, float, str]]:
    """문장마다 한 줄, 글자 수 비율로 시간을 나눈다."""
    parts = [p.replace("...", "").strip() for p in re.split(r"(?<=[.?!])\s+", text)]
    parts = [p for p in parts if p]
    total = sum(len(p) for p in parts)
    cues, t = [], start
    for p in parts:
        d = length * len(p) / total
        for say, show in SUB_TEXT.items():
            p = p.replace(say, show)
        cues.append((t, t + d, p))
        t += d
    return cues


def write_srt(path: Path, cues: list[tuple[float, float, str]]) -> None:
    path.write_text("".join(f"{i}\n{srt_time(a)} --> {srt_time(b)}\n{s}\n\n" for i, (a, b, s) in enumerate(cues, 1)),
                    encoding="utf-8")


async def make_tts(sid: str, text: str, voice: str, rate: str) -> Path:
    key = hashlib.sha1(f"{voice}|{rate}|{text}".encode()).hexdigest()[:8]
    path = OUT / "tts" / f"{sid}_{key}.mp3"
    if not path.exists():  # 대사·목소리가 같으면 다시 만들지 않는다
        path.parent.mkdir(parents=True, exist_ok=True)
        for attempt in range(6):  # 무료 서비스라 연속 요청이면 429가 온다 → 기다렸다 다시
            tmp = path.with_suffix(".part")
            try:
                await edge_tts.Communicate(text, voice, rate=rate).save(str(tmp))
                tmp.replace(path)  # 다 받은 파일만 캐시로 남긴다
                break
            except Exception as e:
                tmp.unlink(missing_ok=True)
                if attempt == 5:
                    raise
                wait = 5 * 2 ** attempt
                print(f"  {sid} TTS 실패({type(e).__name__}), {wait}초 뒤 다시")
                await asyncio.sleep(wait)
        await asyncio.sleep(2)
    return path


def find_visual(sid: str) -> tuple[str, Path | None]:
    for ext in (".mp4", ".mov", ".png", ".jpg"):
        if (p := CLIPS / f"{sid}{ext}").exists():
            return "clip", p
    if sid in FIGURES:
        return "figure", FIGURES[sid]
    return "placeholder", None


def render_segment(sid: str, kind: str, visual: Path | None, audio: Path, length: float, seg_dir: Path) -> Path:
    out = seg_dir / f"{sid}.mp4"
    if kind == "placeholder":
        vin = ["-f", "lavfi", "-i", f"color=c=0x2b2b3a:s=1920x1080:r=30:d={length}"]
        label = f",drawtext=fontfile='{FONT}':text='{sid} 촬영 필요':fontsize=72:fontcolor=white:x=(w-tw)/2:y=(h-th)/2-80"
    elif visual.suffix in (".png", ".jpg"):
        vin, label = ["-loop", "1", "-framerate", "30", "-t", str(length), "-i", str(visual)], ""
    else:
        vin, label = ["-stream_loop", "-1", "-t", str(length), "-i", str(visual)], ""
    # 그림은 아래 자막 자리(120px)를 비우고 위쪽에 둔다
    fit = ("scale=1920:960:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:0:color=0xfbf7ef"
           if kind == "figure" else
           "scale=1920:1080:force_original_aspect_ratio=decrease,pad=1920:1080:(ow-iw)/2:(oh-ih)/2:color=black")
    vf = (f"[0:v]{fit},"
          f"fps=30,format=yuv420p{label},subtitles={sid}.srt:force_style='{SUB_STYLE}'[v];"
          f"[1:a]adelay={int(LEAD * 1000)}:all=1,apad,aformat=sample_rates=48000:channel_layouts=stereo[a]")
    cmd = ["ffmpeg", "-y", "-v", "error", *vin, "-i", str(audio), "-filter_complex", vf, "-map", "[v]", "-map", "[a]",
           "-t", str(length), "-c:v", "libx264", "-preset", "medium", "-crf", "20", "-c:a", "aac", "-b:a", "192k",
           out.name]
    subprocess.run(cmd, cwd=seg_dir, check=True)  # cwd: subtitles 필터에 상대 경로를 쓰려고 (Windows 드라이브 콜론 회피)
    return out


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--voice", default="ko-KR-SunHiNeural", help="edge-tts 목소리 (남성: ko-KR-InJoonNeural)")
    ap.add_argument("--rate", default="-5%", help="말 빠르기, 예: -10%%")
    ap.add_argument("--only", nargs="*", help="이 장면만 다시 렌더 (예: S1-3 S3-8), 최종 합치기는 항상 함")
    args = ap.parse_args()
    for tool in ("ffmpeg", "ffprobe"):
        if not shutil.which(tool):
            sys.exit(f"{tool}이 PATH에 없습니다. winget install Gyan.FFmpeg 후 터미널을 다시 여세요.")

    scenes = parse_script(SCRIPT.read_text(encoding="utf-8"))
    assert scenes and all(t for _, t in scenes), "tts_script.txt에서 장면을 읽지 못했습니다"
    seg_dir = OUT / "segments"
    seg_dir.mkdir(parents=True, exist_ok=True)
    CLIPS.mkdir(parents=True, exist_ok=True)

    all_cues, t0, segments = [], 0.0, []
    print(f"{'장면':6} {'길이':>6}  화면")
    for sid, text in scenes:
        audio = asyncio.run(make_tts(sid, text, args.voice, args.rate))
        speech = probe_duration(audio)
        length = round(LEAD + speech + TAIL, 3)
        cues = subtitle_cues(text, LEAD, speech)
        write_srt(seg_dir / f"{sid}.srt", cues)
        kind, visual = find_visual(sid)
        if kind == "clip" and visual.suffix in (".mp4", ".mov"):
            length = max(length, round(probe_duration(visual), 3))  # 녹화가 대사보다 길면 녹화 길이를 쓴다
        seg = seg_dir / f"{sid}.mp4"
        if args.only is None or sid in args.only or not seg.exists():
            seg = render_segment(sid, kind, visual, audio, length, seg_dir)
        else:
            length = probe_duration(seg)
        all_cues += [(a + t0, b + t0, s) for a, b, s in cues]
        segments.append(seg)
        t0 += length
        print(f"{sid:6} {length:6.1f}s  {kind}{'' if visual is None else ' ' + visual.name}")

    (seg_dir / "list.txt").write_text("".join(f"file '{s.name}'\n" for s in segments), encoding="utf-8")
    final = OUT / "설명영상.mp4"
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", "list.txt", "-c", "copy",
                    str(final)], cwd=seg_dir, check=True)
    write_srt(OUT / "설명영상.srt", all_cues)
    print(f"\n완성: {final} ({t0 / 60:.1f}분), 자막: {OUT / '설명영상.srt'}")


if __name__ == "__main__":
    main()
