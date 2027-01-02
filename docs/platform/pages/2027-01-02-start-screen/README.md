# One start screen for RebarX, RateX and StationX: three options

What the user sees the moment they press a product's button. 2 January 2027. **The owner chose option 2, the same page in all three.** Nothing of it is built yet.

The owner, 2 January 2027: «عاوزين جلسة توحد مفهوم welcome screen الخاص بكل RateX , RebarX , StationX».

`index.html` is the page for the owner, in Arabic, also at https://claude.ai/artifact/T43PYvQKksdA3879yYQNcC (private). The pictures are the window's own page (`platform/mbi.window.web/app` at `0ad7fc583`, with `draw/mock.patch`) at 860 × 560 and 150 %. All projects, prices and dates are invented. RateX's and StationX's marks are stand-ins from Lucide (`tag`, `route`); neither is chosen.

## The owner's answer, 2 January 2027

They pressed «نفس الصفحة بالظبط», whose text read: «مفيش أي حاجة خاصة بأي برنامج، وأبسط في البناء. في RateX هتدوس New project الأول وبعدها تكتب البند: ضغطة زيادة كل مرة.» The other two choices shown were «واحدة وفيها مكان للبرنامج (موصى به)» and «آخر المشاريع في النص». The coordinator asked, and passed the answer on.

- Name, mark, one line, Open…, New project and the last five projects at the left are the same everywhere. **A product has no place of its own on the page,** and its definition keeps no unused slot for one.
- **The line with the date of RateX's newest price goes too.** Option 2's picture still shows it, but the chosen words say that no product has anything of its own.
- RateX's own screen begins after New project.
- It also answers RateX's three first-screen options, and question 10 of #679: Recent stands in the sidebar.

What follows is the study as it was when the owner chose.

## What is there today

The start page is one part already. `ProjectPlaces.Start` (`platform/mbi.window.pages/ProjectPlaces.cs`) gives its words and buttons, and `StartPage` in `PageRoom.tsx` draws it. Neither names a product. Three things are missing once a second product comes:

1. The page does not say which product it is of.
2. "New project" makes the first product's project (`Make`), and a press carries no product (`Pressed`).
3. The start shows only while no project of any product is open (`Start`).

## The options

| | 1. One page with a place for the product (recommended) | 2. The same page for all | 3. Recent projects in the middle |
|---|---|---|---|
| Name, mark, one line; Open… and New project | The same in all three | The same | The same |
| Recent projects | In the sidebar, five | In the sidebar, five | On the page, with folder and date |
| A product's own way to begin | One optional place in the middle. RateX puts its box there | None | None |
| RebarX gives up | "Start or open a project" becomes its name and line | The same | The same |
| RateX gives up | Its question "What do you want to price?" becomes its name and line | The box: one more press at each start | The box |
| StationX gives up | Nothing | Nothing | Nothing |
| All three give up | Nothing | Nothing | An earlier project is not in sight once a project is open |

**Why 1 is recommended.** It is the same page everywhere, and no product loses its quickest way to begin. Claude's window also starts with a box to type in, with its choices beside it, and lists the earlier sessions in its sidebar ([its desktop page](https://code.claude.com/docs/en/desktop)). That RateX begins best by typing an item is its session's finding, not measured with users.

This choice also answers two open ones: option 1 here is RateX's own option 1, options 2 and 3 are its option 3, and its option 2 (straight to the bill) falls away. Options 1 and 2 are "yes" to question 10 of #679 (Recent in the sidebar).

## The same in every option

- **The name stands at one height** in every product, whatever is under it.
- **Keyboard:** the focus stands on New project, or in the product's box. Ctrl+N makes a project, Ctrl+O opens one, as today.
- **"New" in the sidebar makes an empty project at once** in every product. RateX's drawing had it open the start instead.
- **Recent is the pressed product's**, five at most, and is not there when it is empty. All of them stand on the Projects page. "Remove from list" never touches the file; the words are Office's ([Microsoft](https://support.microsoft.com/office/b70b195a-eaba-4750-87d3-d9723820137e)). Five, and only the pressed product's, are this session's own choices.
- **Another product's project is open:** the press still shows the pressed product's start, with that project in the sidebar. The top row names the product and no row is lit.
- **A file that is gone, or slow:** the built sentences (`DiskErrors.cs:56`, `ProjectPlaces.cs`). "Find file…" and "Remove from list" are new.
- **Under 768 px** the sidebar is closed, and Recent stands behind its button. In a window under 450 px high the mark stands beside the name.

## What a product supplies

| | RebarX | RateX | StationX |
|---|---|---|---|
| Name and mark | Built | Mark not chosen | Mark not chosen |
| One line (draft, from `ModuleCatalog.cs` where it has one) | Reinforcement shop drawings of piles | Prices for the items of a bill | Bridge geometry along a road |
| Files | Its `.xlsx` | Its `.xlsx` | Its `.xlsx` |
| One more line, optional | None | The date of its newest price | None |
| Its own way to begin, optional (option 1) | None | A box: a hint, one value (the place), what the typed letters find | None |

## Measured

- Text contrast on the start page is 6.19 or more in Clay and mbi, light and dark (4.5 is needed). The main button and the box's hint are not in that figure: they are the built controls' colours, and RateX's study measured 4.67 and more for its box.
- Nothing scrolls, also at 600 × 400, the window's smallest. No words are cut on the page.
- Not seen: Mint, an Arabic product line, and a screen reader.

## How it is drawn

1. In a copy of `platform/mbi.window.web/app/src` at `0ad7fc583`, apply `draw/mock.patch`. The patch never merges as code.
2. `node build.mjs`, which also needs `platform/mbi.platform/Window/LucideIcons.cs` in its place.
3. In `draw`: `mkdir shots`, then `MOCK_PAGE=<built page, relative to draw> FRAME_DATA=<tests/Web.Tests/js/frame.data.js, copied as .mjs> node shot.mjs`.
4. Save each picture as WebP in `img`, then `python -X utf8 build.py`.
