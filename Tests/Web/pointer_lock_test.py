"""Checks the pointer lock flow of the Web build in Chromium and WebKit.

Written by Claude Code; conversation transcript:
llm/transcripts/transcript_2026-11-03_09-17_947466ec-4ff3-4e0f-ba6e-e16d37978d59.md.

Run it through run.sh, which starts the container and the virtual display.
"""

import argparse
import base64
import functools
import http.server
import json
import pathlib
import sys
import threading
import time

from playwright.sync_api import sync_playwright

PORT = 8000
VIEWPORT = {"width": 1280, "height": 800}

# Button centers as fractions of the canvas size.
START_BUTTON = (0.5, 0.442)
RESUME_BUTTON = (0.5, 0.442)

# Time after an Escape exit that the Resume button stays disabled.
RESUME_DELAY = 1.0

LAUNCH_ARGS = {
    "chromium": ["--mute-audio", "--use-angle=swiftshader", "--enable-unsafe-swiftshader"],
    "webkit": [],
}


class QuietHandler(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *args):
        pass


def serve(root):
    handler = functools.partial(QuietHandler, directory=root)
    server = http.server.ThreadingHTTPServer(("127.0.0.1", PORT), handler)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    return server


class Run:
    def __init__(self, browser_name, page, out):
        self.browser_name = browser_name
        self.page = page
        self.out = out
        self.problems = []
        self.steps = []
        self.step_index = 0
        self.console_log = (out / "console.log").open("w")
        page.on("console", self._on_console)
        page.on("pageerror", lambda error: self.problems.append(f"pageerror: {error}"))
        page.on("dialog", self._on_dialog)

    def _on_console(self, message):
        self.console_log.write(f"{message.type}: {message.text}\n")
        self.console_log.flush()
        if message.type == "error":
            self.problems.append(f"console: {message.text}")

    def _on_dialog(self, dialog):
        self.problems.append(f"dialog: {dialog.message}")
        dialog.dismiss()

    def canvas_point(self, fraction):
        box = self.page.locator("#unity-canvas").bounding_box()
        return box["x"] + box["width"] * fraction[0], box["y"] + box["height"] * fraction[1]

    def click(self, fraction):
        x, y = self.canvas_point(fraction)
        self.page.mouse.move(x, y)
        self.page.mouse.down()
        # One Unity frame between the press and the release.
        self.page.wait_for_timeout(100)
        self.page.mouse.up()

    def locked(self):
        return self.page.evaluate("document.pointerLockElement !== null")

    def banner(self):
        return self.page.evaluate(
            "(() => { const e = document.querySelector('#unity-warning'); return e ? e.innerText.trim() : ''; })()")

    def record(self, name, expect_locked):
        self.page.wait_for_timeout(500)
        self.step_index += 1
        self.page.screenshot(path=str(self.out / f"{self.step_index:02d}-{name}.png"))
        locked = self.locked()
        banner = self.banner()
        problems = list(self.problems)
        self.problems.clear()
        if banner:
            problems.append(f"banner: {banner}")
        passed = expect_locked in (None, locked) and not problems
        self.steps.append({"step": name, "locked": locked, "expected_locked": expect_locked,
                           "problems": problems, "passed": passed})
        status = "PASS" if passed else "FAIL"
        print(f"[{self.browser_name}] {status} {name}: locked={locked} expected={expect_locked} {problems}",
              flush=True)


# Chrome rejects the promise during its cooldown after an Escape exit.
REJECT_REQUEST = ("() => Promise.reject(new DOMException("
                  "'Pointer lock cannot be acquired immediately after the user has exited the lock.', 'SecurityError'))")
# Safari refuses a request outside a user gesture.
THROW_REQUEST = "() => { throw new DOMException('Pointer lock requires a user gesture.', 'NotAllowedError'); }"


def refuse_lock(run, name, refusal):
    """Exits the lock, then makes the game's next lock request fail like a browser refusal."""
    calls = run.page.evaluate(f"""new Promise(resolve => {{
        const canvas = document.querySelector('#unity-canvas');
        const refuse = {refusal};
        let calls = 0;
        canvas.requestPointerLock = () => {{ calls++; return refuse(); }};
        document.addEventListener('pointerlockchange', () => {{
            canvas.dispatchEvent(new MouseEvent('mousedown', {{bubbles: true}}));
            delete canvas.requestPointerLock;
            resolve(calls);
        }}, {{once: true}});
        document.exitPointerLock();
    }})""")
    if calls != 1:
        run.problems.append(f"the game made {calls} lock requests, expected 1")
    run.record(name, expect_locked=False)


# Share of canvas pixels whose color changes by more than 32 in one channel.
PIXEL_CHANGE = """async ([first, second]) => {
    const load = source => new Promise(resolve => {
        const image = new Image();
        image.onload = () => resolve(image);
        image.src = 'data:image/png;base64,' + source;
    });
    const images = await Promise.all([load(first), load(second)]);
    const pixels = images.map(image => {
        const canvas = document.createElement('canvas');
        canvas.width = image.width;
        canvas.height = image.height;
        const context = canvas.getContext('2d');
        context.drawImage(image, 0, 0);
        return context.getImageData(0, 0, image.width, image.height).data;
    });
    let changed = 0;
    for (let i = 0; i < pixels[0].length; i += 4) {
        const difference = Math.max(Math.abs(pixels[0][i] - pixels[1][i]),
            Math.abs(pixels[0][i + 1] - pixels[1][i + 1]), Math.abs(pixels[0][i + 2] - pixels[1][i + 2]));
        if (difference > 32) changed++;
    }
    return changed / (pixels[0].length / 4);
}"""


def check_look(run):
    """Moves the mouse and checks that the browser reports movement and the camera turns."""
    page = run.page
    box = page.locator("#unity-canvas").bounding_box()

    def shot():
        return base64.b64encode(page.screenshot(clip=box)).decode()

    page.evaluate("window.lookMovement = 0;"
                  "document.addEventListener('mousemove', e => { window.lookMovement += Math.abs(e.movementX); });")
    still_before = shot()
    page.wait_for_timeout(300)
    before = shot()
    page.mouse.move(*run.canvas_point((0.7, 0.5)), steps=10)
    page.wait_for_timeout(300)
    after = shot()

    movement = page.evaluate("window.lookMovement")
    if movement == 0:
        # WebKit automation sends mouse moves with movementX 0, so the event carries the movement itself.
        print(f"[{run.browser_name}] look: automation sent no movementX, dispatching mousemove events", flush=True)
        for _ in range(10):
            page.evaluate("document.querySelector('#unity-canvas').dispatchEvent("
                          "new MouseEvent('mousemove', {bubbles: true, movementX: 20}))")
            page.wait_for_timeout(30)
        page.wait_for_timeout(300)
        after = shot()
        movement = page.evaluate("window.lookMovement")

    noise = page.evaluate(PIXEL_CHANGE, [still_before, before])
    change = page.evaluate(PIXEL_CHANGE, [before, after])
    print(f"[{run.browser_name}] look: movementX sum={movement} pixel change={change:.3f} noise={noise:.3f}", flush=True)
    if change < max(0.1, 3 * noise):
        run.problems.append(f"the camera did not turn: pixel change {change:.3f}, noise {noise:.3f}")


def run_browser(playwright, browser_name, out_root, probe):
    out = out_root / browser_name
    out.mkdir(parents=True, exist_ok=True)
    browser = getattr(playwright, browser_name).launch(headless=False, args=LAUNCH_ARGS[browser_name])
    page = browser.new_page(viewport=VIEWPORT)
    run = Run(browser_name, page, out)

    page.goto(f"http://127.0.0.1:{PORT}/index.html")
    try:
        page.wait_for_function(
            "document.querySelector('#unity-loading-container') && "
            "getComputedStyle(document.querySelector('#unity-loading-container')).display === 'none'",
            timeout=180_000)
    except Exception:
        page.screenshot(path=str(out / "load-timeout.png"))
        browser.close()
        raise
    page.wait_for_timeout(3000)
    run.record("main-menu", expect_locked=False)

    if not probe:
        run.click(START_BUTTON)
        run.record("after-start", expect_locked=True)

        check_look(run)
        run.record("after-look", expect_locked=True)

        # A real browser handles Escape itself and does not send the key to a locked page.
        page.evaluate("document.exitPointerLock()")
        run.record("after-escape", expect_locked=False)

        run.click(RESUME_BUTTON)
        run.record("resume-during-delay", expect_locked=False)

        page.wait_for_timeout(int(RESUME_DELAY * 1000) + 500)
        run.click(RESUME_BUTTON)
        run.record("resume-after-delay", expect_locked=True)

        refuse_lock(run, "rejected-request-is-silent", REJECT_REQUEST)

        page.wait_for_timeout(int(RESUME_DELAY * 1000) + 500)
        run.click(RESUME_BUTTON)
        run.record("resume-after-rejection", expect_locked=True)

        refuse_lock(run, "thrown-request-is-silent", THROW_REQUEST)

    browser.close()
    return run.steps


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--build", required=True, help="Folder with index.html of the Web build.")
    parser.add_argument("--out", required=True, help="Folder for screenshots and results.json.")
    parser.add_argument("--browsers", default="chromium,webkit")
    parser.add_argument("--probe", action="store_true", help="Load the main menu and take one screenshot.")
    args = parser.parse_args()

    out_root = pathlib.Path(args.out)
    out_root.mkdir(parents=True, exist_ok=True)
    server = serve(args.build)
    results = {}
    try:
        with sync_playwright() as playwright:
            for browser_name in args.browsers.split(","):
                started = time.time()
                try:
                    results[browser_name] = run_browser(playwright, browser_name, out_root, args.probe)
                except Exception as error:
                    print(f"[{browser_name}] ERROR {error}", flush=True)
                    results[browser_name] = [{"step": "run", "passed": False, "problems": [str(error)]}]
                print(f"[{browser_name}] took {time.time() - started:.0f} s", flush=True)
    finally:
        server.shutdown()

    (out_root / "results.json").write_text(json.dumps(results, indent=2))
    passed = all(step["passed"] for steps in results.values() for step in steps)
    print("ALL PASSED" if passed else "SOME STEPS FAILED", flush=True)
    sys.exit(0 if passed else 1)


if __name__ == "__main__":
    main()
