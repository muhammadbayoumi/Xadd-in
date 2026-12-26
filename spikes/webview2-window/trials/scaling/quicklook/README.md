# Two screens: does a WebView2 window stay right between two scalings?

A throwaway program for [#1955](https://github.com/muhammadbayoumi/Xadd-in/issues/1955). `drive.py` moves its window with the real mouse and keyboard, and measures it after every step: the window's DPI against the screen's, the page's ratio and size against the window's, and the painted pixels up to all four edges.

Run on 2026-12-26 on Windows 11, with two screens of 1920x1080 side by side: 125 % (main) and 100 %.

## Result: pass

| Checked | Result |
|---|---|
| Full run | 102 of 102 checks, then the driver stopped on a fault of its own |
| The part after that, closing and opening again | 16 of 16, twice |
| A click against the pointer | 0 pixels apart, on both screens |
| Time until the page was painted right after a step | 0.4 s at most |

The steps were: a slow drag with a stop half way, five quick rounds, three rounds with Win+Shift+arrow, minimize and restore, maximize on each screen and send it to the other, resize by the corner, end the browser process on each screen and drag across after it, and open again on the second screen. On both screens: typing in English and Arabic, clicks on the drawing, wheel, moving the drawing, a list and the browser's small menu.

## Two faults found in the window's own code, both fixed here

1. **The window opened smaller on the second screen,** 880x560 in place of 1100x700. `SetWindowPlacement` gives it the right size, then Windows scales it once more because it changes screen. A second call on its new screen puts it right.
2. **The window grew by 2x8 pixels each time it came back from minimized or maximized on the second screen.** WinForms sets the size again with the frame of the main screen's scale. `QuickWindow.WndProc` refuses that.

## Not tested

- Changing a screen's scale while the window is on it, and unplugging a screen.
- Scalings other than 125 % and 100 %, and a second graphics card.
- The window inside Excel on two screens. This program declares the DPI awareness that Excel does, but it is not Excel.

## The old way, for contrast

`drive.py <folder> old` opens the same window without the Per Monitor v2 block. Windows then stretches the picture: see `result/the-old-way-on-100.png`.

## Run it again

```
dotnet build -c Release
python -X utf8 drive.py <folder for results>
```

It takes about two minutes, and stops by itself when somebody moves the mouse. `scale` in place of `old` waits for a person to change the second screen's scale, and measures before and after.
