#!/usr/bin/env python3
"""
Drive the coaches' LED signs from your own program, through ETS2 Utilities.

In the app, on the Destination display page, turn on the LED signs and tick "Let my other
programs send pictures and text to the LED signs" (port 4127 unless you changed it). Only
programs on this PC can reach it. Everything you send is an override: it stays on the signs
until you wash it off. A picture must be exactly 128x32, 144x19 or 160x24: it goes to the
signs of that size.

Needs Python 3.8 or newer, nothing else.

    python display_api.py status
    python display_api.py image sign.png
    python display_api.py image sign.bmp --led FFCC00 --fit fit
    python display_api.py text "Venice"
    python display_api.py text "Venice" "Next Stop: Verona"
    python display_api.py preset kmb
    python display_api.py pages page1.png page2.png --seconds 6 1.5
    python display_api.py wash
    python display_api.py demo pictures/

Add --port 1234 if you picked another port in the app.
"""

import argparse
import base64
import json
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

PICTURES = {".png", ".bmp", ".jpg", ".jpeg", ".gif"}


class Display:
    """The app's display API on this PC."""

    def __init__(self, port=4127):
        self.base = f"http://127.0.0.1:{port}"

    def _call(self, method, path, body=None, query=None):
        url = self.base + path
        if query:
            url += "?" + urllib.parse.urlencode(query)
        request = urllib.request.Request(url, data=body, method=method)
        if body is not None:
            request.add_header("Content-Type", "application/octet-stream")
        try:
            with urllib.request.urlopen(request, timeout=15) as reply:
                return json.loads(reply.read().decode("utf-8"))
        except urllib.error.HTTPError as error:
            # The app explains what went wrong in the reply's "error".
            return json.loads(error.read().decode("utf-8"))
        except urllib.error.URLError as error:
            raise SystemExit(
                f"Can't reach ETS2 Utilities at {self.base} ({error.reason}). Is the app open, with "
                '"Let my other programs send pictures and text" ticked on this port?')

    def status(self):
        """The LED signs' state, and their sizes."""
        return self._call("GET", "/status")

    def image(self, picture, led=None, fit=None):
        """
        Shows a picture (PNG, JPG, BMP or GIF bytes, or a file path) until washed off.
        led="FFCC00" lights every lit pixel in one colour; fit is "fit", "fill" or "stretch".
        Leave them out to use the app's own settings for override pictures.
        """
        if isinstance(picture, (str, Path)):
            picture = Path(picture).read_bytes()
        query = {k: v for k, v in {"led": led, "fit": fit}.items() if v}
        return self._call("POST", "/display/image", body=picture, query=query)

    def text(self, top, bottom=None):
        """Shows one or two rows of text (the second smaller) until washed off."""
        lines = top if bottom is None else f"{top}\n{bottom}"
        return self._call("POST", "/display/text", body=lines.encode("utf-8"))

    def preset(self, nickname):
        """Shows one of the override pictures in the app, by its nickname."""
        return self._call("POST", "/display/preset/" + urllib.parse.quote(nickname, safe=""))

    def pages(self, pictures, seconds, led=None, fit=None):
        """
        Shows pictures of one sign size in turn, each for its own seconds, round and round, until
        washed off. pictures: bytes or file paths; seconds: one number per picture.
        """
        items = []
        for picture, secs in zip(pictures, seconds):
            if isinstance(picture, (str, Path)):
                picture = Path(picture).read_bytes()
            items.append({"image": base64.b64encode(picture).decode("ascii"), "seconds": secs})
        body = {"pages": items}
        if led:
            body["led"] = led
        if fit:
            body["fit"] = fit
        return self._call("POST", "/display/pages", body=json.dumps(body).encode("utf-8"))

    def wash(self, size=None):
        """
        Takes the override off: back to the static display and the display during a trip.
        size="128x32" washes off only the signs of that size.
        """
        return self._call("DELETE", "/display", query={"size": size} if size else None)


def report(reply):
    print(json.dumps(reply, indent=2, ensure_ascii=False))
    if not reply.get("ok"):
        sys.exit(1)


def demo(display, folder, seconds):
    """Shows some text, then every picture in a folder in turn, then washes it off."""
    report(display.status())
    report(display.text("ETS2 Utilities", "Display API demo"))
    time.sleep(seconds)
    if folder:
        for picture in sorted(p for p in Path(folder).iterdir() if p.suffix.lower() in PICTURES):
            print(f"Showing {picture.name}")
            report(display.image(picture))
            time.sleep(seconds)
    report(display.wash())


def main():
    parser = argparse.ArgumentParser(description="Drive the coach destination display through ETS2 Utilities.")
    parser.add_argument("--port", type=int, default=4127, help="the port set in the app (default 4127)")
    commands = parser.add_subparsers(dest="command", required=True)

    commands.add_parser("status", help="show the LED signs' state")

    image = commands.add_parser("image", help="show a picture file until washed off")
    image.add_argument("file")
    image.add_argument("--led", help="one LED colour, e.g. FFCC00")
    image.add_argument("--fit", choices=["fit", "fill", "stretch"])

    text = commands.add_parser("text", help="show one or two rows of text until washed off")
    text.add_argument("top")
    text.add_argument("bottom", nargs="?")

    preset = commands.add_parser("preset", help="show one of the app's override pictures by nickname")
    preset.add_argument("nickname")

    pages = commands.add_parser("pages", help="show pictures of one sign size in turn until washed off")
    pages.add_argument("files", nargs="+")
    pages.add_argument("--seconds", type=float, nargs="+", default=[6, 1.5],
                       help="seconds for each page; the last one is used for the rest (default 6 1.5)")
    pages.add_argument("--led", help="one LED colour, e.g. FFCC00")
    pages.add_argument("--fit", choices=["fit", "fill", "stretch"])

    wash = commands.add_parser("wash", help="take the override off")
    wash.add_argument("--size", help="only the signs of this size, e.g. 128x32")

    show = commands.add_parser("demo", help="text, then every picture in a folder, then wash")
    show.add_argument("folder", nargs="?")
    show.add_argument("--seconds", type=float, default=5, help="how long each one stays (default 5)")

    args = parser.parse_args()
    display = Display(args.port)
    if args.command == "status":
        report(display.status())
    elif args.command == "image":
        report(display.image(args.file, args.led, args.fit))
    elif args.command == "text":
        report(display.text(args.top, args.bottom))
    elif args.command == "preset":
        report(display.preset(args.nickname))
    elif args.command == "pages":
        seconds = [args.seconds[min(i, len(args.seconds) - 1)] for i in range(len(args.files))]
        report(display.pages(args.files, seconds, args.led, args.fit))
    elif args.command == "wash":
        report(display.wash(args.size))
    elif args.command == "demo":
        demo(display, args.folder, args.seconds)


if __name__ == "__main__":
    main()
