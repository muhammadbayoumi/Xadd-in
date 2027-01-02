# How the platform is built

Read this before you plan or build in any of the owner's projects: Xadd-in (RebarX, StationX and RateX), Oxygen, mbi-lab and mbi-skills. It takes about five minutes.

The law is ["Separation" in CLAUDE.md](../../CLAUDE.md#separation-every-product-every-project). This page explains it, and where the two differ, CLAUDE.md is right. It shows what we build towards, so a part named here may not be built yet, and what is marked "Goal" is not. What stands is in [`modules/`](../../modules), [`platform/`](../../platform) and [ModuleCatalog.cs](../../mbiXaddin/Core/Modules/ModuleCatalog.cs). How far we are is in the plans, linked from [the order](#the-order).

**Before you start, answer four questions** in your plan, or in the task you give a builder. If one has no clear answer, stop and say so.

1. Which part does the task change?
2. Does a shared part do it already?
3. Does it make one part use another, and [may it](#who-may-use-whom)?
4. Does [the order](#the-order) allow it now?

## Why parts

Everything is built once, and built to stay. A new product adds its engine, its project half, its pages and its button. A new program, such as AutoCAD, adds its host. Everything else is used as it is. If you have to copy code, or write a calculation again, something stands in the wrong part.

## The parts

| Part (its name in CLAUDE.md) | Its job | Never in it | Where |
|---|---|---|---|
| **Engine** (Core) | The product's rules and calculations: one complete request in, one result out | A window, a host, a file or the network | `mbi.<product>.core` |
| **Project half** (Project file) | The product's tables, what is checked in each column, and its sheets. It makes the engine's request and keeps every value used | A calculation, or opening and saving a file | `mbi.<product>.project` |
| **Pages** (Interface) | The product's content in the window: what the user sees and can do, as data | A calculation, or its own colours, buttons or behaviour | `mbi.<product>.pages` |
| **Project file** | Opens, saves, recovers and joins the `.xlsx`, one for each product and project, without Excel | A product's table or rule | `mbi.project.core`, `mbi.project.file` |
| **Window** (Interface) | Draws every product's pages, all in the same way. What differs is data in the pages | A product's name or rule | `mbi.window.*` |
| **Drawings** | Sheets as shapes, written as PDF, DWG or DXF | A product's sheet | `mbi.drawing.core`, `mbi.cad` |
| **Data** | Brings the published tables to this computer. Goal: it also answers questions about them, with their age | A rule, a window or a product's name | `mbiXaddin/Infrastructure` today. It moves out when the owner approves a second program |
| **Host** (Host adapter) | What only its program can do: the ribbon, the open workbook, starting the other parts | A rule, a calculation, or the name of a product's type | `mbiXaddin/` for Excel |
| **Oxygen** (Interface) | How everything looks, and how each control behaves | Anything of one product | [Its own project](https://github.com/muhammadbayoumi/Oxygen) |
| **mbi-lab** | Collects and checks prices and other lists, and publishes them as tables | A paid or private price in a published table | Its own project |

Each product also needs a button in the add-in's ribbon, a row in `ModuleCatalog.cs`, and a small entry, `mbi.<product>.ui`, which the add-in loads by the name in that row. `mbi.platform` holds the contract for loading it: `IModule` and `IModuleHost`.

**Build nothing new on the old window:** most of the `Window` and `Drawing` folders of `mbi.platform`, and a part of `mbi.rebarx.ui`. `mbi.window.*` replaces it, and [#3210](https://github.com/muhammadbayoumi/Xadd-in/issues/3210) says what stays.

## Who may use whom

```mermaid
flowchart TD
    host["Host<br/>Excel today"]
    subgraph product["One product"]
        pages["Pages<br/>what is seen"]
        half["Project half<br/>tables, sheets"]
        engine["Engine<br/>calculations"]
    end
    subgraph shared["Shared by every product"]
        window["Window<br/>draws the pages"]
        drawings["Drawings<br/>PDF, DWG, DXF"]
        file["Project file<br/>the .xlsx"]
        data["Data<br/>on this computer"]
    end
    oxygen["Oxygen<br/>the look"]
    lab["mbi-lab<br/>publishes lists"]

    host -. "loads it by name" .-> product
    host --> window
    host --> file
    host --> data
    pages --> window
    pages --> half
    half --> engine
    half --> drawings
    half --> file
    window --> file
    window --> oxygen
    data --> lab
```

An arrow means "may use", and these are the main ones. None goes back, and none goes from one product to another.

- **An engine uses the .NET base library alone,** and no shared part. What it needs comes in its request.
- **A product may use only some assemblies of a part:** `mbi.project.core` of the project file, `mbi.drawing.core` of the drawings and, for its pages, `mbi.window.core` and `mbi.window.pages` of the window. Only `mbi.<product>.ui` calls `mbi.cad`, which writes DWG and DXF. Only the add-in calls `mbi.project.file`, which opens and saves.
- **A product never calls its program or the data.** Its project half or its pages ask through a C# interface in a shared part that they may use, most often `mbi.project.core`, and the host answers, as the add-in answers `IContentHasher` in `mbiXaddin/PlatformBridge`.
- **Tests hold this.** The whole list is in [DependencyRuleTests.cs](../../tests/Modules.Tests/DependencyRuleTests.cs). If one turns red, the code is in the wrong part: only the owner may loosen a row.

## Where a new piece of code goes

The first yes decides. If there is none, ask the owner.

| | Ask | If yes, it goes to |
|---|---|---|
| 1 | Does it collect, check or publish a list, such as prices? | mbi-lab |
| 2 | Is it a colour, a size, a control such as a list with a search, or how a control behaves? | Oxygen first, then the window |
| 3 | Can only Excel, AutoCAD or a browser do it? | The host, behind a C# interface in a shared part |
| 4 | Is it a figure or a row that a user or an engineer may correct, such as a price or a waste percentage? | A published table. What the user types over it goes in the project. A limit from a design code is a rule: see 6 |
| 5 | Would another product need it if only its data changed? | A shared part: the window for what is shown, the project file for what is typed or kept and for each kind of check (such as "no name twice"), the drawings for what is drawn, the data for bringing or looking up a published table. The product only names its tables and columns. A calculation that two engines need has no part yet: ask the owner |
| 6 | Is it a rule or a calculation? | The product's engine, tested with figures that come from outside the code |
| 7 | Is it what the product keeps or prints, or what its user sees in the window? | Its project half, or its pages |

## What every product keeps to

- **Missing is not zero.** A value that is not there is shown as missing, with the reason.
- **Every price shows its source and its date.**
- **A project stays as it was saved.** It keeps the values it used and shows the results it was saved with. New data changes them only when the user asks. A change in our own calculation is another question, in [#679](https://github.com/muhammadbayoumi/Xadd-in/issues/679).
- **Save, insert and export are three actions:** the project's own file, the open workbook, and a file to hand over.
- **Each screen is compared with Claude's window and with Oxygen before it merges.**

## The order

The owner approved it on 2 January 2027. Its steps, and what each waits for, are in [#679](https://github.com/muhammadbayoumi/Xadd-in/issues/679). Every other link here is the plan of its step.

1. **RebarX first:** [the sheets of its first real project](https://github.com/muhammadbayoumi/Xadd-in/issues/3186), and [the move from the old window](https://github.com/muhammadbayoumi/Xadd-in/issues/3210) to [the new one](https://github.com/muhammadbayoumi/Xadd-in/issues/1969). RebarX has the first claim on every builder and reviewer.
2. **[One window for every product, with the same start page](https://github.com/muhammadbayoumi/Xadd-in/issues/3248),** so that RateX and StationX have their place in it.
3. **RateX (#679) and StationX ([its phase 1](https://github.com/muhammadbayoumi/Xadd-in/milestone/1)) side by side, screen by screen,** each with one open pull request of code, starting at the press on the product's button. The owner chooses a screen from pictures. First the screen, finished and merged, then what works behind it, then the next screen. While a screen waits, #679 says what its builder does, such as a calculation that needs no window. Until what is behind it works, the product stays `Dark` in `ModuleCatalog.cs`: only Developer builds show it.
4. **The data, at the same time as 1 to 3:** first what the ribbon shows today is put right, then a short list of real prices, then more.
5. **Later, each on the owner's word:** [AutoCAD and Civil 3D](https://github.com/muhammadbayoumi/Xadd-in/issues/3026), the web, and a server for paid tables.

## In the other projects

- **Oxygen** names no product. What a product lacks is added there.
- **mbi-lab** promises a table: one key for each row, its source and its date. Goal: a version mark that changes with the table. How it collects is its own matter.
- **mbi-skills** holds how we plan, hand over and review. A task for a builder names the part it changes and quotes the rules it must keep, because a builder may have no network.

Older designs, such as [STATIONX-DESIGN.md](../stationx/STATIONX-DESIGN.md), still explain much of the code. Where they differ, follow CLAUDE.md and this page.
