# RebarX Settings in the MBI web window

This interactive study shows how the sidebar and top bar work together. It opens **Cage joints** in **Release**, with a local example in Clay light. The example is editable. Closing or reloading the page discards edits.

[Settings design and owner decisions](https://github.com/muhammadbayoumi/Xadd-in/issues/1948) · [Shared web window](https://github.com/muhammadbayoumi/Xadd-in/issues/1969)

## What is approved

The owner decided this on 2026-12-28, [in their own words on #1948](https://github.com/muhammadbayoumi/Xadd-in/issues/1948#issuecomment-8151342935).

| Area | State | What it says |
| --- | --- | --- |
| Sidebar | Approved | Settings replaces the list of pages with its topics and a search. **Back to RebarX** brings the pages back. The chosen field, the edits and the undo history stay. **MBI Window** stays at the foot of both lists. |
| Top bar | Approved | Navigation, the project and the page's title stay in place. The title and the commands follow the page. |
| Workspace, its diagram and editor, side pane, status line | Still open | They are drawn here so that the two approved areas can be seen in use. |

## Try the two levels

1. Edit **Maximum lifted cage length**. Click **Back to RebarX** above the search box. The RebarX pages replace the topics in the same sidebar. The field, diagram and reference stay in place.
2. Open **Settings** again. The same topic and field are selected. **Undo** still undoes the edit. Search and the changed-only filter also survive the round trip.
3. Choose **Cover & spacing**. The workspace title changes while the top bar still identifies the project and page. Use **Back** and **Forward** in the top bar to travel between topics. In Release, both arrows skip topics available only in Debug.
4. Open **MBI Window** at the foot of either list to change **Appearance**. This affects the window. Project values belong to **RebarX Settings**.

At narrow widths the menu opens over the page. Use the navigation button in the top bar to see it. The compact row also gives access to search, topic selection and the return arrow.

## Compare the screens

| State | Clay light at 1400 × 800 | Mint dark at 600 × 560 |
| --- | --- | --- |
| Original standalone study | [Before](shots/1400-before.png) | [Before](shots/600-before.png) |
| RebarX pages | [Pages](shots/1400-pages.png) | [Pages](shots/600-pages.png) |
| Settings topics | [Topics](shots/1400-topics.png) | [Topics](shots/600-topics.png) |
| Top bar and page menu | [More](shots/1400-top.png) | [More](shots/600-top.png) |
| Workspace | [Docked sidebar](shots/1400-topics.png) | [Compact row](shots/600-workspace.png) |

![Cage joints with the topic index and the MBI web top bar](shots/1400-topics.png)

## Run locally

The study was made on main at `29037741c`. The frame's sources change after it: if a later checkout no longer builds, use that one.

Use Node 24 and a Git clone containing [the Layout A commit](https://github.com/muhammadbayoumi/Xadd-in/commit/658985fd556bebe7ae4692a30e53b136490b2ec8). From this directory run the following commands. Skip the first if the web app's locked dependencies are installed.

```sh
npm --prefix ../../../../platform/mbi.window.web/app ci --ignore-scripts --no-audit --no-fund
node build.mjs
```

Open `view/index.html` in a browser. Append `?nav=main` for the RebarX list or `?pack=mint&light=dark` for the second appearance. With Python Playwright and Microsoft Edge installed, run `python -B -X utf8 check_navigation.py` to verify both sizes offline and refresh the pictures.

## Boundaries

- The web frame comes from this checkout. The local bundler supplies the flat index at the sidebar's project slot and connects the existing editor to the frame. The browser simulates window sizing. The build writes only to the ignored `view/` directory.
- The six page assets and the colour stylesheet come from the fixed study commit above. The check reads no current project table or workbook. It runs on request, outside automated test discovery.
- Piles, Reinforcement and Drawings are disabled examples of sibling pages. Window guide, example selection and build mode are controls for reviewers. The host supplies the commands for each real page.
- The sidebar and top bar are the subject of the comparison. The examples do not prescribe engineering values or change product code.
