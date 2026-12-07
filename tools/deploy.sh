#!/usr/bin/env bash
# adb로 연결된 모든 Quest에 APK를 병렬 설치하고, 선택적으로 config.json을 push한다.
#
# 사용법: tools/deploy.sh [-a apk] [-c config.json] [-s serial] [-p package] [-o]
#   -o  APK 설치 없이 config.json만 push (-c 필요)
set -u

APK="Builds/Quest/app.apk"
CONFIG=""
SERIAL=""
PACKAGE="com.jobexperience.world"
CONFIG_ONLY=0

while getopts "a:c:s:p:o" opt; do
    case "$opt" in
        a) APK="$OPTARG" ;;
        c) CONFIG="$OPTARG" ;;
        s) SERIAL="$OPTARG" ;;
        p) PACKAGE="$OPTARG" ;;
        o) CONFIG_ONLY=1 ;;
        *) echo "사용법: $0 [-a apk] [-c config.json] [-s serial] [-p package] [-o]"; exit 1 ;;
    esac
done

# adb 찾기: $ADB 환경변수 → PATH → 이 프로젝트 버전 Unity에 포함된 adb → 설치된 아무 Unity의 adb
find_adb() {
    [ -n "${ADB:-}" ] && { echo "$ADB"; return; }
    command -v adb && return
    local hub="/c/Program Files/Unity/Hub/Editor" suffix="Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe"
    local version_file version
    version_file="$(dirname "$0")/../ProjectSettings/ProjectVersion.txt"
    if [ -f "$version_file" ]; then
        version="$(head -n 1 "$version_file" | sed 's/^m_EditorVersion:[[:space:]]*//' | tr -d '\r')"
        [ -x "$hub/$version/$suffix" ] && { echo "$hub/$version/$suffix"; return; }
    fi
    ls -d "$hub"/*/"$suffix" 2>/dev/null | sort -r | head -n 1
}
ADB="$(find_adb)"
[ -n "$ADB" ] && [ -x "$ADB" ] || { echo "adb를 찾을 수 없습니다. platform-tools를 PATH에 추가하거나 ADB=경로 로 지정하세요."; exit 1; }
echo "adb: $ADB"
[ "$CONFIG_ONLY" = 1 ] && [ -z "$CONFIG" ] && { echo "-o 에는 -c 가 필요합니다."; exit 1; }
[ "$CONFIG_ONLY" = 1 ] || [ -f "$APK" ] || { echo "APK가 없습니다: $APK (먼저 Tools/Build/Build Quest)"; exit 1; }
[ -z "$CONFIG" ] || [ -f "$CONFIG" ] || { echo "config 파일이 없습니다: $CONFIG"; exit 1; }

REMOTE_DIR="/sdcard/Android/data/$PACKAGE/files"
RESULT_DIR="$(mktemp -d)"
trap 'rm -rf "$RESULT_DIR"' EXIT

deploy_one() {
    local id="$1" out
    if [ "$CONFIG_ONLY" != 1 ]; then
        out="$("$ADB" -s "$id" install -r "$APK" 2>&1)"
        if [ $? -ne 0 ] || ! grep -q "Success" <<<"$out"; then
            echo "실패: install - $(tail -n 1 <<<"$out")" > "$RESULT_DIR/$id"
            return
        fi
    fi

    if [ -n "$CONFIG" ]; then
        # 앱을 한 번도 실행하지 않았으면 files 폴더가 없으므로 먼저 만든다.
        "$ADB" -s "$id" shell mkdir -p "$REMOTE_DIR" >/dev/null 2>&1
        out="$("$ADB" -s "$id" push "$CONFIG" "$REMOTE_DIR/config.json" 2>&1)"
        if [ $? -ne 0 ]; then
            echo "실패: config push - $(tail -n 1 <<<"$out")" > "$RESULT_DIR/$id"
            return
        fi
    fi

    echo "성공" > "$RESULT_DIR/$id"
}

targets=()
while read -r id state; do
    [ -z "$id" ] && continue
    [ -n "$SERIAL" ] && [ "$id" != "$SERIAL" ] && continue
    if [ "$state" = "device" ]; then
        targets+=("$id")
    else
        echo "실패: 상태 '$state' (USB 디버깅 허용 확인)" > "$RESULT_DIR/$id"
    fi
done < <("$ADB" devices | tail -n +2 | tr -d '\r')

if [ ${#targets[@]} -eq 0 ] && [ -z "$(ls -A "$RESULT_DIR")" ]; then
    echo "연결된 기기가 없습니다."
    exit 1
fi

echo "대상 기기 ${#targets[@]}대: ${targets[*]:-}"
for id in "${targets[@]}"; do
    deploy_one "$id" &
done
wait

echo
echo "===== 배포 결과 ====="
total=0
failed=0
for f in "$RESULT_DIR"/*; do
    [ -e "$f" ] || continue
    total=$((total + 1))
    result="$(cat "$f")"
    [ "$result" = "성공" ] || failed=$((failed + 1))
    printf "%-24s %s\n" "$(basename "$f")" "$result"
done
echo "성공 $((total - failed)) / 전체 $total"

exit $failed
