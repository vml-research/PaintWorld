"""페인팅 팀 규약 샘플 캐릭터를 캐릭터 서버(POST /api/character)에 올린다. 표준 라이브러리만 사용.

실행: python tools/seed_test_characters.py [--url http://127.0.0.1:8081] [--samples ../3D_Paninting/Contract/samples]

샘플별 확인 포인트는 3D_Paninting/Contract/samples/README.md 참고.
12번은 일부러 규약을 어긴 샘플이라 400이 정상이다.
"""

import argparse
import json
import sys
import urllib.error
import urllib.request
import uuid
from pathlib import Path

DEFAULT_SAMPLES = Path(__file__).resolve().parents[2] / "3D_Paninting" / "Contract" / "samples"


def post_multipart(url: str, fields: dict[str, str], files: dict[str, tuple[str, str, bytes]]) -> tuple[int, str]:
    boundary = uuid.uuid4().hex
    body = bytearray()
    for name, value in fields.items():
        body += f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"\r\n\r\n'.encode()
        body += value.encode("utf-8") + b"\r\n"
    for name, (filename, content_type, data) in files.items():
        body += f"--{boundary}\r\n".encode()
        body += f'Content-Disposition: form-data; name="{name}"; filename="{filename}"\r\n'.encode()
        body += f"Content-Type: {content_type}\r\n\r\n".encode()
        body += data + b"\r\n"
    body += f"--{boundary}--\r\n".encode()

    req = urllib.request.Request(url, data=bytes(body), method="POST",
                                 headers={"Content-Type": f"multipart/form-data; boundary={boundary}"})
    try:
        with urllib.request.urlopen(req, timeout=10) as res:
            return res.status, res.read().decode("utf-8")
    except urllib.error.HTTPError as e:
        return e.code, e.read().decode("utf-8")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--url", default="http://127.0.0.1:8081", help="캐릭터 서버 주소")
    parser.add_argument("--samples", type=Path, default=DEFAULT_SAMPLES, help="{id}.json + {id}.png 샘플 폴더")
    args = parser.parse_args()
    base_url = args.url.rstrip("/")

    samples = sorted((p for p in args.samples.glob("*.json") if p.stem.isdigit()), key=lambda p: int(p.stem))
    if not samples:
        print(f"샘플이 없습니다: {args.samples}")
        return 1

    uploaded = 0
    for json_path in samples:
        png_path = json_path.with_suffix(".png")
        if not png_path.exists():
            print(f"SKIP {json_path.stem}: PNG 없음")
            continue

        json_text = json_path.read_text(encoding="utf-8")
        char_id = str(json.loads(json_text).get("id", json_path.stem))
        try:
            status, body = post_multipart(f"{base_url}/api/character", {"id": char_id, "json": json_text},
                                          {"file": (png_path.name, "image/png", png_path.read_bytes())})
        except OSError as e:
            print(f"서버에 연결할 수 없습니다 ({base_url}): {e}")
            return 1

        ok = status == 200
        uploaded += ok
        print(f"{'OK ' if ok else 'ERR'} {char_id}: {status} {body.strip()[:300]}")

    print(f"완료: {uploaded}/{len(samples)} (12번 같은 규약 위반 샘플은 400이 정상)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
