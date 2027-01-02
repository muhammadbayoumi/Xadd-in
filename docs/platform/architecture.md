# How the platform is built

Read this before you plan or build in any of the owner's projects: Xadd-in (RebarX, StationX and RateX), Oxygen, mbi-lab and mbi-skills. It takes about five minutes.

The law is ["Separation" in CLAUDE.md](../../CLAUDE.md#separation-every-product-every-project). This page explains it, and where the two differ, CLAUDE.md is right. It shows what we build towards. How far we are is in [the plans](#the-plans).

**Before you start, answer four questions** in your plan, or in the task you give a builder. If one has no clear answer, stop and say so before anything is built.

1. Which part does the task change?
2. Does a shared part do it already?
3. Does it make one part use another, and [may it](#who-may-use-whom)?
4. Does [the order](#the-order) allow it now?

## Why parts

Everything is built once, and built to stay.

| When we add | We write | We use as it is |
|---|---|---|
| A product | Its engine, its project half, its pages and its button | Everything else |
| A program, such as AutoCAD | Its host | Everything else |

If a new product has to copy code for windows, files or tables, or a new program has to write a calculation again, something stands in the wrong part.

## The parts

In brackets: the part's name in CLAUDE.md, where it has another one there.

| Part | Its job | Never in it | Where |
|---|---|---|---|
| **Engine** (Core) | The product's rules and calculations: one complete request in, one result out | A window, a host, a file or the network | `mbi.<product>.core` |
| **Project half** (Project file) | The product's tables, their checks and its sheets. It makes the engine's request and keeps every value used | Opening or saving a file | `mbi.<product>.project` |
| **Pages** (Interface) | The product's content in the window: what the user sees and can do, as data | Its own colours, buttons or behaviour | `mbi.<product>.pages` |
| **Project file** | Opens, saves, recovers and joins a project's `.xlsx`, without Excel | A product's table or rule | `mbi.project.core`, `mbi.project.file` |
| **Window** (Interface) | Draws every product's pages, all in the same way | A product's name or rule | `mbi.window.*` |
| **Drawings** | Sheets as shapes, written as PDF, DWG or DXF | A product's sheet | `mbi.drawing.core`, `mbi.cad` |
| **Data** | Brings the published tables to this computer, and answers questions about them with their age | A rule, a window or a product's name | `mbiXaddin/Infrastructure` today, a part of its own when a second program needs it |
| **Host** (Host adapter) | What only its program can do: the ribbon, the open workbook, starting the other parts | Rules or calculations | `mbiXaddin/` for Excel |
| **Oxygen** (Interface) | How everything looks, and how each control behaves | Anything of one product | [Its own project](https://github.com/muhammadbayoumi/Oxygen) |
| **mbi-lab** | Collects and checks prices and other lists, and publishes them as tables | A paid or private price in a published table | Its own project |

Each product also has a small entry, `mbi.<product>.ui`. The add-in loads it by its name in [ModuleCatalog.cs](../../mbiXaddin/Core/Modules/ModuleCatalog.cs). `mbi.platform` is the contract between the two.

## Who may use whom

```mermaid
flowchart TD
    host["Host<br/>one for each program, Excel today"]
    subgraph product["One product: RebarX, StationX or RateX"]
        pages["Pages<br/>what the user sees, as data"]
        half["Project half<br/>its tables, checks and sheets"]
        engine["Engine<br/>rules and calculations"]
    end
    subgraph shared["Shared by every product"]
        window["Window<br/>draws the pages"]
        drawings["Drawings<br/>PDF, DWG, DXF"]
        file["Project file<br/>opens and saves the .xlsx"]
        data["Data<br/>the tables on this computer"]
    end
    oxygen["Oxygen<br/>look and behaviour"]
    lab["mbi-lab<br/>collects, checks, publishes"]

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

An arrow means "may use". These are the main ones, and none goes back.

- **The window never asks which product it draws.** What differs between products is data in their pages.
- **A product never calls its program or the data.** What it needs from them, it asks for through a C# interface in a shared part, and the host answers.
- **The add-in names no type of a product.** It loads the product and hands its pages to the window.
- **Tests hold this.** The whole list, assembly by assembly, is in [DependencyRuleTests.cs](../../tests/Modules.Tests/DependencyRuleTests.cs). [PlatformBridgeFolderRuleGuardTests.cs](../../tests/Sync.Tests/PlatformBridgeFolderRuleGuardTests.cs) keeps our types in one folder of the add-in.

## Where a new piece of code goes

The first yes decides.

| | Ask | If yes, it goes to |
|---|---|---|
| 1 | Does it collect, check or publish a list, such as prices? | mbi-lab |
| 2 | Is it a colour, a size, a control, or how a control behaves? | Oxygen first, then the window |
| 3 | Can only Excel, AutoCAD or a browser do it? | The host, behind a C# interface in a shared part |
| 4 | Is it a figure or a row that a user or an engineer may correct? | A published table or the project, where they see it. A limit from a design code is a rule: see 6 |
| 5 | Would another product need it if only its data changed? | A shared part: the window for what is shown, the project file for what is kept or checked, the drawings for what is drawn |
| 6 | Is it a rule or a calculation? | The product's engine, tested with figures that come from outside the code |
| 7 | Is it what the product keeps or prints, or what its user sees in the window? | Its project half, or its pages |

## What every product keeps to

- **Missing is not zero.** A value that is not there is shown as missing, with the reason.
- **Every price shows its source and its date.**
- **A project stays as it was saved.** It keeps the values it used and shows the results it was saved with. New data changes them only when the user asks.
- **Save, insert and export are three actions:** the project's own file, the open workbook, and a file to hand over.
- **Each screen is compared with Claude's window and with Oxygen before it merges.** What Oxygen lacks is added to Oxygen.

## The order

The owner approved it on 2 January 2027.

1. **RebarX first:** the sheets of its first real project, and the move from the old window to the new one. RebarX has the first claim on every builder and reviewer.
2. **One window for every product,** so that RateX and StationX have their place in it.
3. **RateX and StationX side by side, screen by screen,** each with one open pull request. It begins at the press on the product's button. First the screen, finished and merged, then what works behind it, then the next screen. The owner chooses each screen from pictures before it is built. A screen with nothing behind it yet stays in Developer builds.
4. **The data, beside them:** first what the ribbon shows today is put right, then a short list of real prices, then more.
5. **Later, each on the owner's word:** AutoCAD and Civil 3D, the web, and a server for paid tables.

## The plans

Progress is never written on this page.

| Plan | Where |
|---|---|
| RateX, and the order above step by step | [#679](https://github.com/muhammadbayoumi/Xadd-in/issues/679) |
| StationX | [#126](https://github.com/muhammadbayoumi/Xadd-in/issues/126) |
| The window, and one window for every product | [#1969](https://github.com/muhammadbayoumi/Xadd-in/issues/1969), [#3027](https://github.com/muhammadbayoumi/Xadd-in/issues/3027) |
| RebarX's first real project | [#3186](https://github.com/muhammadbayoumi/Xadd-in/issues/3186) |
| The end of the old window: build nothing new on it | [#3210](https://github.com/muhammadbayoumi/Xadd-in/issues/3210) |
| AutoCAD and Civil 3D | [#3026](https://github.com/muhammadbayoumi/Xadd-in/issues/3026) |

## In the other projects

- **Oxygen** names no product. A product that lacks something asks for it there, and draws nothing of its own.
- **mbi-lab** promises a table: one key for each row, its source, its date, and a version mark that changes with the table. How it collects is its own matter.
- **mbi-skills** holds how we plan, hand over and review. A task for a builder links this page and names the part it changes.

Older designs, such as [STATIONX-DESIGN.md](../stationx/STATIONX-DESIGN.md), still explain much of the code. Where they differ, follow CLAUDE.md and this page.
