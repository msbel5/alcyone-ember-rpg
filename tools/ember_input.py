r"""Exercise an already running Windows player via OS input. No Unity test hooks.

Install pywin32 and Pillow. Start a disposable test profile, e.g. from PowerShell:
  $game = Start-Process .\Builds\Windows64\alcyone-ember-rpg.exe -ArgumentList '-screen-fullscreen 0 -screen-width 1280 -screen-height 720' -PassThru
  python tools/ember_input.py --pid $game.Id --run town --portrait-wait 20
  python tools/ember_input.py --pid $game.Id --run walk
  python tools/ember_input.py --pid $game.Id --steps key:w:0.6 look:-40:5 shot:door key:e wait:1 shot:inside
  python tools/ember_input.py --pid $game.Id --steps key:r expect:dm click:650:451 "type:who is missing" key:enter wait:8 shot:answer

Use a separate test account or back up saves first. Normal game autosaves apply.
Keep Ember focused and unobstructed. Loss of focus, F12 or a screen timeout stops
the run without closing the game. Inspect the PNGs and resume with --steps or
--run create from a creation screen. Keystrokes are evidence of input only.
"""

import argparse
import ctypes
from itertools import groupby
from pathlib import Path
import re
import tempfile
import time

from PIL import ImageGrab
import win32api
import win32con as vk
import win32gui
import win32process


PLAYER = Path(__file__).resolve().parents[1] / "Builds/Windows64/alcyone-ember-rpg.exe"
KEYS = {"esc": vk.VK_ESCAPE, "enter": vk.VK_RETURN, "space": vk.VK_SPACE, "tab": vk.VK_TAB}
KEYS.update((c, ord(c.upper())) for c in "abcdefghijklmnopqrstuvwxyz0123456789")


def gold(rgb):
    r, g, b = rgb
    return r > 195 and g > 150 and b < 120


def menu_rows(im):
    # Long, solid matching strips near both edges exclude the button captions.
    def button(y):
        r, g, b = im.getpixel((475, y))
        return (r, g, b) == im.getpixel((805, y)) and 35 <= r <= 95 and r > g > b

    rows = []
    for matches, run in groupby(range(210, 620), button):
        if matches:
            ys = list(run)
            if 30 <= len(ys) <= 47:
                rows.append(ys[len(ys) // 2])
    # Avoid mistaking Open World for The Missing if the first row is obscured.
    if len(rows) not in (5, 6) or rows[0] > 315:
        return []
    return rows if all(48 <= b - a <= 56 for a, b in zip(rows, rows[1:])) else []


def stage(im):
    # The wizard has eleven progress segments and ten smaller answer dots.
    p = lambda x, y: im.getpixel((x, y))
    if p(12, 10)[0] < 22 and gold(p(100, 68)):
        step = sum(gold(p(100 + i * 108, 68)) for i in range(11))
        if step == 5:
            dots = sum(1 for bright, _ in groupby(range(480, 590), lambda x: gold(p(x, 89))) if bright)
            return f"q{1 + dots}"
        if step == 10 and not gold(p(1133, 676)):
            return "generating"
        return f"cc{step}"
    if p(400, 698) == p(510, 698) and gold(p(400, 698)):  # the ends of the fatigue bar
        return "hud"
    if gold(p(897, 450)) and gold(p(945, 450)):
        return "dm"
    if p(250, 65) == p(475, 90) == (26, 20, 16):
        return "inventory" if p(890, 110) == (26, 20, 16) else "sheet"
    if p(315, 430) == p(959, 556) == (242, 219, 158):
        return "dialog"
    if p(12, 10)[0] < 40 and any(gold(p(602, y)) and gold(p(678, y)) for y in range(420, 560)):  # the page's gold button
        return "intro"
    return "menu" if menu_rows(im) else "unknown"


class Player:
    def __init__(self, args):
        self.out = args.out or Path(tempfile.mkdtemp(prefix="EmberInput-"))
        self.out.mkdir(parents=True, exist_ok=True)
        print(f"Evidence: {self.out.resolve()}", flush=True)
        self.pid = args.pid
        self.serial = 0
        self.timeout = args.timeout
        # Keep the handle open to prevent PID reuse for the whole input session.
        self.process = win32api.OpenProcess(vk.PROCESS_QUERY_INFORMATION | vk.PROCESS_VM_READ, False, args.pid)
        actual = Path(win32process.GetModuleFileNameEx(self.process, 0))
        if not actual.samefile(args.exe):
            raise RuntimeError(f"Unexpected executable {actual}")
        deadline = time.monotonic() + args.timeout
        while time.monotonic() < deadline:
            self.hwnd = win32gui.GetForegroundWindow()
            if self.hwnd and win32process.GetWindowThreadProcessId(self.hwnd)[1] == self.pid:
                if win32gui.GetClientRect(self.hwnd) == (0, 0, 1280, 720):
                    self.guard()
                    return
            time.sleep(.2)
        raise RuntimeError("No focused 1280x720 game window")

    def guard(self):
        if (self.hwnd != win32gui.GetForegroundWindow()
                or win32process.GetWindowThreadProcessId(self.hwnd)[1] != self.pid
                or win32gui.GetClientRect(self.hwnd) != (0, 0, 1280, 720)
                or win32gui.IsIconic(self.hwnd)
                or any(win32api.GetAsyncKeyState(k) & 0x8000 for k in
                       (vk.VK_F12, vk.VK_CONTROL, vk.VK_MENU, vk.VK_LWIN, vk.VK_RWIN))):
            raise RuntimeError("Focus, size or modifier keys changed. Input stopped.")
        return win32gui.ClientToScreen(self.hwnd, (0, 0))

    def wait(self, seconds):
        end = time.monotonic() + seconds
        while True:
            self.guard()
            left = end - time.monotonic()
            if left <= 0:
                break
            time.sleep(min(.04, left))

    def capture(self):
        x, y = self.guard()
        frame = ImageGrab.grab((x, y, x + 1280, y + 720), all_screens=True)
        if self.guard() != (x, y):
            raise RuntimeError("Window moved")
        return frame

    def shot(self, tag, im=None):
        if not re.fullmatch(r"[a-zA-Z0-9_-]+", tag):
            raise ValueError("Expected plain screenshot name")
        im = im or self.capture()
        self.serial += 1
        path = self.out / f"{self.serial:02d}-{tag}.png"
        with path.open("xb") as handle:
            im.save(handle, "PNG")
        print(f"{path.name} [{stage(im)}]", flush=True)

    def expect(self, *names, timeout=7):
        end = time.monotonic() + timeout
        while True:
            im = self.capture()
            current = stage(im)
            if current in names:
                return current, im
            if time.monotonic() >= end:
                self.shot("paused", im)
                raise RuntimeError(f"Expected {names}, saw {current}. No further input.")
            self.wait(.18)

    def press(self, code, seconds):
        scan = win32api.MapVirtualKey(code, 0)
        self.guard()
        try:
            win32api.keybd_event(code, scan, 0, 0)
            self.wait(seconds)
        finally:
            win32api.keybd_event(code, scan, vk.KEYEVENTF_KEYUP, 0)

    def key(self, name, seconds=.09):
        self.press(KEYS[name], seconds)

    def type_line(self, text):
        if not re.fullmatch("[a-z0-9 ]{1,240}", text):
            raise ValueError("Expected plain lowercase text")
        thread = win32process.GetWindowThreadProcessId(self.hwnd)[0]
        layout = win32api.GetKeyboardLayout(thread)
        for letter in text:
            code = win32api.VkKeyScanEx(letter, layout)
            if code not in range(1, 256):
                raise ValueError(f"Character {letter!r} requires a modifier")
            self.press(code, .045)
            self.wait(.045)

    def click(self, x=None, y=None):
        if x is not None:
            if not (0 <= x < 1280 and 0 <= y < 720):
                raise ValueError("Click outside client")
            left, top = self.guard()
            win32api.SetCursorPos((left + x, top + y))
            self.wait(.10)
        self.guard()
        if win32gui.WindowFromPoint(win32api.GetCursorPos()) != self.hwnd:
            raise RuntimeError("Mouse outside game or window occluded")
        try:
            win32api.mouse_event(vk.MOUSEEVENTF_LEFTDOWN, 0, 0)
            self.wait(.10)
        finally:
            win32api.mouse_event(vk.MOUSEEVENTF_LEFTUP, 0, 0)
        self.wait(.2)

    def look(self, x, y):
        for i in range(8):
            self.guard()
            dx, dy = (v * (i + 1) // 8 - v * i // 8 for v in (x, y))
            win32api.mouse_event(vk.MOUSEEVENTF_MOVE, dx, dy)
            self.wait(.035)


def create(game, args):
    choices = {1: [(604, 453)], 2: [(620, 219)], 3: [(620, 219)], 4: [(620, 219)],
               6: [(725, 165)], 8: [(200, 345), (585, 178)]}
    stages = [f"cc{i}" for i in range(1, 12)]
    stages[4:5] = [f"q{i}" for i in range(1, 11)]
    if args.run == "town":
        _, im = game.expect("menu", timeout=args.timeout)
        game.shot("menu", im)
        game.click(640, menu_rows(im)[0])
    else:
        current, _ = game.expect(*stages, timeout=args.timeout)
        stages = stages[stages.index(current):]
    for name in stages:
        _, im = game.expect(name, timeout=args.timeout if name in ("cc1", "cc10") else 10)
        if name.startswith("q"):
            answer = args.answers[int(name[1:]) - 1]
            game.shot(name + "-" + answer, im)
            game.click(625, 170 + "abc".index(answer) * 46)
            continue
        step = int(name[2:])
        if step == 9 and args.portrait_wait > 0:
            game.shot("portrait-before", im)
            game.wait(args.portrait_wait)
        for x, y in choices.get(step, []):
            game.click(x, y)
        _, im = game.expect(name)
        game.shot(name, im)
        if step == 11:
            game.click(640, 682)
        elif gold(im.getpixel((1133, 676))):
            game.click(1175, 684)
        else:
            raise RuntimeError("Continue button disabled. No further input.")
    scene, im = game.expect("intro", "hud", timeout=args.timeout)
    game.shot(scene, im)
    if scene == "intro":
        game.key("enter")
    game.expect("hud")


def walk(game):
    game.expect("hud")
    game.shot("start")
    for key in "wasd":
        game.key(key, .55)
        game.wait(.18)
        game.shot("move-" + key)
        game.expect("hud")
    for name, x, y in [("right", 72, 0), ("down", 0, 36), ("up", 0, -36), ("left", -72, 0)]:
        game.look(x, y)
        game.shot(name)
        game.expect("hud")
    for key, modal in [("c", "sheet"), ("i", "inventory"), ("r", "dm"), ("e", "dialog")]:
        game.key(key)
        game.wait(.65)
        _, im = game.expect(modal)
        game.shot(modal, im)
        game.key("esc")
        game.expect("hud")
    game.shot("return")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--pid", type=int, required=True)
    parser.add_argument("--exe", type=Path, default=PLAYER, help="Expected player binary")
    parser.add_argument("--out", type=Path, help="New evidence folder, defaults to a temporary directory")
    parser.add_argument("--timeout", type=float, default=180, help="Startup and load timeout in seconds")
    parser.add_argument("--portrait-wait", type=float, default=0, help="Wait for async artwork before accepting")
    parser.add_argument("--answers", default="bbacbaabbb")
    parser.add_argument("--run", choices=["town", "create", "walk"])
    parser.add_argument("--steps", nargs="+", default=[],
                        help="key:w[:seconds] click:x:y fire look:dx:dy type:words wait:seconds expect:stage shot:name")
    args = parser.parse_args()
    if not re.fullmatch("[abc]{10}", args.answers) or not (args.run or args.steps):
        parser.error("Supply --run or --steps. Answers must be ten a/b/c letters.")
    ctypes.windll.user32.SetProcessDPIAware()
    game = Player(args)
    if args.run in ("town", "create"):
        create(game, args)
    if args.run in ("town", "walk"):
        walk(game)
    for step in args.steps:
        action, *params = step.split(":")
        if action == "key":
            game.key(params[0], *map(float, params[1:]))
        elif action == "type":
            game.type_line(*params)
        elif action in ("look", "click"):
            getattr(game, action)(*map(int, params))
        elif action == "fire":
            game.click()
        elif action == "wait":
            game.wait(float(params[0]))
        elif action == "expect":
            game.expect(*params)
        elif action == "shot":
            game.shot(*params)
        else:
            parser.error("Unknown step " + step)


if __name__ == "__main__":
    main()
