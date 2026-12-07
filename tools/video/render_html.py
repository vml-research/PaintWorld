"""시간으로 그리는 HTML 장면(window.render(t))을 30fps 영상으로 만든다.

uv run --with playwright tools/video/render_html.py docs/video/fig_e_build.html 18.5 Builds/Video/clips/S1-7.mp4
페이지는 1920x1080, window.render(초)가 그 순간 화면을 그린다 (이미지는 미리 다 불러 둔다).
"""
import argparse, subprocess
from pathlib import Path
from playwright.sync_api import sync_playwright

ap = argparse.ArgumentParser()
ap.add_argument("html"); ap.add_argument("seconds", type=float); ap.add_argument("out")
ap.add_argument("--fps", type=int, default=30)
a = ap.parse_args()

frames = round(a.seconds * a.fps)
ff = subprocess.Popen(["ffmpeg", "-v", "error", "-y", "-f", "image2pipe", "-framerate", str(a.fps), "-i", "-",
                       "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p", a.out], stdin=subprocess.PIPE)
with sync_playwright() as p:
    b = p.chromium.launch(channel="msedge")
    page = b.new_page(viewport={"width": 1920, "height": 1080})
    page.goto(Path(a.html).resolve().as_uri())
    page.wait_for_function("typeof window.render === 'function' && [...document.images].every(i => i.complete)")
    page.evaluate("document.fonts.ready")
    for i in range(frames):
        page.evaluate(f"window.render({i / a.fps})")
        ff.stdin.write(page.screenshot(type="png"))
    b.close()
ff.stdin.close()
if ff.wait():
    raise SystemExit("ffmpeg 실패")
print(f"{a.out}: {frames} 프레임")
