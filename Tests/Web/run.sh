#!/usr/bin/env bash
# Runs the pointer lock test in Chromium and WebKit inside Docker.
# Usage: Tests/Web/run.sh <Web build folder> <output folder> [extra test arguments]
# Make the build with: Unity -batchmode -quit -buildTarget WebGL -executeMethod WebTestBuild.Build -buildOutput <folder>
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
build="$(cd "$1" && pwd)"
mkdir -p "$2"
out="$(cd "$2" && pwd)"
shift 2

docker build -q -t physicsworld-webtest "$here" > /dev/null
docker run --rm --init --ipc=host \
    -v "$here:/tests:ro" -v "$build:/build:ro" -v "$out:/out" \
    physicsworld-webtest \
    xvfb-run -a -s "-screen 0 1280x800x24" python3 /tests/pointer_lock_test.py --build /build --out /out "$@"
