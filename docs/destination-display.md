# Destination display

Your own text or pictures on the coaches' front destination displays: the game's own display, and LED
signs in real sign sizes. Each can be turned on alone. The page has three tabs: **Static display**,
**During a trip** and **Override**.

Each display has its own static display (a fixed text or picture): the fallback, shown without a trip, and
during a trip when that display's trip mode is Off. The game's display has one, and each LED sign size has
its own.

The mod is one unpacked folder, `ets2u_busdisplay_<tag>`.

## The game's own display

The coaches' front display ("standard destination display" upgrade) is a small UI window
(`ui/dashboard/bus_panel_generic.sii` in `dlc_bus.scs`) whose one text element the game fills with the
job's destination, through the template `txt.dlc_bus.bus_panel` in `ui/template/dashboard_text.dlc_bus.sii`:
font, size, colour, and `%0` for the game's text.

During a trip it shows: nothing new (the static display stays), the game's own display, or the game's
display with a route number (your text with `{destination}` and a fixed or random 3-digit route number, in
the game's font).

- It's all in the template: the static display and a fixed text are baked into the mod and work without
  the app.
- Switching between the static display and the trip display, and a random route number, need the app
  running: the game gives plugins no way to write to this display, so the app rewrites the template in the
  game's memory and makes the game redraw. That stays off while TruckersMP runs.
- The game won't redraw on the first trip after it starts, so that trip keeps the static display.
- A static picture shows in plain pixels under the game's own LED grid.

## LED signs in real sizes

**Add LED signs in real sign sizes** adds three destination display upgrades to every coach (Volvo 9700,
MAN Lion's, Scania Touring) in the upgrade shop: 128 × 32, 144 × 19 and 160 × 24 LEDs, at the stock sign's
price. Each is a model the app generates: one round LED per pixel on a dark backing box, 10 mm apart (9 mm
for the Volvo's 128 × 32), centred where the stock sign sits. On the MAN and Scania it's seen from the cab
too (the Volvo's sign sits in a closed box). Apply, restart the game, then fit one at a service shop.

**Glow between lit LEDs** (on by default): a faint layer just behind the dots shows the same picture at
30 % brightness, so the gaps between lit LEDs glow in their colour. Far away each LED is a pixel or less on
screen and the game's anti-aliasing (TAA) blends the dots with dark gaps, making text soft and dim; the glow
keeps it solid. Up close the dots still show. Untick it for dots on black only.

The app draws them, one pixel per LED: each LED shows one pixel of a small texture (128 × 33, 144 × 20 or
160 × 25, the last row a marker), and the plugin rewrites that texture on the graphics card. So they change
at once, on every trip (the first one too) and without one:

- **Static display**: per size, nothing, a fixed text in an LED colour, or a picture of that exact size.
- **During a trip**: off (each size's static display stays), the destination, your text with
  `{destination}` and a fixed or random route number, or two rows (the destination, and the next stop below
  it; one row on the last leg), in an LED colour, with a preview on every size. These take effect at once,
  without Apply.
- **Override picture**: one of your pictures (each with a nickname, its size listed), on the signs of its
  size at once until you press Wash, in its own colours or one LED colour. A picture of no sign's size
  can't be sent.

Text on the signs is real LED lettering: a 5 × 7 dot font with European accents, made two, three or four
times bigger for taller rows (filling in the steps of curves and diagonals, keeping corners square), as big
as fits. Characters it doesn't have (Chinese, for example) are drawn from a system font at the row's size.

They need the plugin, the app running and the game on DirectX 11 (its default) or OpenGL; with Vulkan the
signs stay dark. Off while TruckersMP runs.

## Local API

Other programs on the same PC can send pictures and text to the LED signs through a small local API (off
by default). [Sign Controller](https://github.com/3TW2527/ets2u-sign-controller), a separate app with an
ERIC+-style keypad, uses it to put HELEN destination pictures on the signs, pages and bus full included.
The release includes `examples\display_api.py`, a Python example that uses only the standard
library:

```
python display_api.py text "Venice" "Next Stop: Verona"
python display_api.py image sign.png
python display_api.py preset <nickname>
python display_api.py pages page1.png page2.png --seconds 6 1.5
python display_api.py wash
python display_api.py wash --size 128x32
```

`POST /display/pages` takes pages of one sign size that take turns, each for its own time, as JSON:
`{"pages": [{"image": "<base64 PNG>", "seconds": 6}, {"image": "...", "seconds": 1.5}]}`, with optional
`"led"` and `"fit"` like `/display/image`. `DELETE /display?size=128x32` washes off only that size.

## Saved texts

The saved-texts list is a plain text file (`%APPDATA%\ets2u\destination_texts.txt`, one `route | text` per
line), searched from disk, so it can hold millions of lines.
