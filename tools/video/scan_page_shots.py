"""S2-7: /scan 페이지에 사진을 실제로 올리고 상태별 전체 페이지 스크린샷을 남긴다 (휴대폰 크기).

uv run --with playwright tools/video/scan_page_shots.py <사진> <출력 폴더> [--url http://127.0.0.1:8081]
서버에 TRELLIS 작업기가 연결돼 있어야 한다. 후보가 나오면 고르지 않고 끝낸다 (버리기는 따로).
"""
import argparse, time
from pathlib import Path
from playwright.sync_api import sync_playwright

ap = argparse.ArgumentParser()
ap.add_argument("photo"); ap.add_argument("out"); ap.add_argument("--url", default="http://127.0.0.1:8081")
ap.add_argument("--name", default="초록 공룡")
a = ap.parse_args()
out = Path(a.out); out.mkdir(parents=True, exist_ok=True)

with sync_playwright() as p:
    b = p.chromium.launch(channel="msedge")
    page = b.new_page(viewport={"width": 412, "height": 892}, device_scale_factor=2, is_mobile=True, has_touch=True, locale="ko-KR")
    page.goto(a.url + "/scan")
    page.wait_for_function("!document.getElementById('worker').textContent.includes('확인 중')")
    page.wait_for_timeout(500)
    page.screenshot(path=out / "0_empty.png", full_page=True)
    for i in range(1, len(a.name) + 1):  # 한 글자씩 → 타자 장면용
        page.fill("#name", a.name[:i])
        page.screenshot(path=out / f"1_name_{i}.png", full_page=True)
    page.set_input_files("#photo", a.photo)
    page.wait_for_timeout(300)
    page.screenshot(path=out / "2_ready.png", full_page=True)
    page.click("#send-photo")
    page.wait_for_function("/대기|만드는/.test(document.getElementById('status').textContent)")
    page.screenshot(path=out / "3_sent.png", full_page=True)
    t0 = time.time()
    last = ""
    while True:
        s = page.text_content("#status")
        if s != last:
            last = s
            page.screenshot(path=out / f"4_{int(time.time() - t0):04d}.png", full_page=True)
            print(f"{time.time() - t0:7.0f}s {s}", flush=True)
        if "마음에 드는" in s or "bad" in (page.get_attribute("#status", "class") or ""):
            break
        page.wait_for_timeout(2000)
    page.wait_for_function("[...document.querySelectorAll('#choices img')].every(i => i.complete && i.naturalWidth)")
    page.wait_for_timeout(500)
    page.screenshot(path=out / "5_choose.png", full_page=True)
    print("job", page.evaluate("activeJob"))
    b.close()
