# MindMesh Studio

[![.NET 11](https://img.shields.io/badge/.NET-11.0-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-Native%20Windows%20Desktop-239120?style=flat-square)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![Dependencies](https://img.shields.io/badge/NuGet%20Dependencies-0-5AD8A6?style=flat-square)](#architecture)
[![License: MIT](https://img.shields.io/badge/License-MIT-6EA8FE?style=flat-square)](LICENSE)

**MindMesh Studio** is an original, zero-dependency, local-first desktop thinking studio built with **C# and .NET 11**. It combines a live **60fps force-directed knowledge graph**, a real-time **`[[Wiki-Link]]` Markdown editor**, and a note-attached **Deep Focus Sprint tracker** in a sleek warm-obsidian native Windows interface — with **no Electron overhead, no cloud account, and zero external NuGet dependencies**.

---

## Why MindMesh Studio in 2026?

In an era saturated with ephemeral AI-generated text and subscription-locked cloud note apps, your most durable competitive advantage is a **personally curated, local-first network of ideas** that you own completely:

- **Instant native speed**: compiles directly to a crisp .NET 11 Windows desktop binary with custom double-buffered GDI+ graphics and Windows 11 DWM dark title-bar integration.
- **Plain Markdown longevity**: every note is a standard `.md` file with clean YAML frontmatter stored in a regular folder on your disk — friendly to Git, grep, backups, and any text editor.
- **Thinking + execution unified**: instead of passive note hoarding, attach **25 / 45 / 60 / custom-minute Deep Focus Sprints** directly to the idea you are working on and watch focus minutes compound on each node.

---

## Studio Layout Preview

```text
+---------------------------------------------------------------------------------------------------+
| ● MindMesh Studio [Workspace]   [+ New Note] [Tag Edges] [Physics: On] [Fit View] [Find Path] ... |
+------------------------+-----------------------------------------------+--------------------------+
| [Search notes, #tags]  |                                 100% | Live   | Deep Work & Focus        |
|                        |                 (Local-First)                 | ● ● ● ● ● ●   [Pin] [Del]|
| FILTER BY TAG          |                /      ^                       | tags: focus, workflow    |
| [All] [Orphans] [#pkm] |               v        \                      +--------------------------+
| [#architecture] [#ai]  |   (Zettelkasten) ----> [MindMesh Hub]         | # Deep Work & Focus      |
|                        |         \               /       \             |                          |
| KNOWLEDGE NOTES        |          v             v         v            | Attach timed sprints to  |
| ▌● MindMesh Hub        |     (Systems) ---> (AI-Era) <-- (Focus)       | [[MindMesh Studio Hub]]  |
|    -> 6  <- 4   50m    |                                    |          | and review during your   |
|  ● Deep Work & Focus   |                                    v          | [[Weekly Synthesis]].    |
|    -> 2  <- 3   75m    |                             (Weekly Ritual)   +--------------------------+
|  ● Local-First Soft.   |                                               | CONNECTIONS (3<- | 2->)  |
|    -> 3  <- 2   45m    |                                               | [<- Hub] [-> Ritual]     |
|                        |                                               +--------------------------+
|                        |                                               | DEEP FOCUS SPRINT        |
|                        | Drag node | Right-click pin | Scroll zoom     | 25:00  [25m][45m][60m]   |
| 8 notes | 20 links     | Double-click canvas for new note              | [Start Sprint]  Today 25m|
+------------------------+-----------------------------------------------+--------------------------+
```

---

## Core Features

### Interactive Force-Directed Knowledge Graph (`GraphCanvasControl`)
- **Genuine 2D physics simulation (`ForceGraphEngine`)**: Coulomb inverse-square pairwise repulsion, Hooke spring attraction along `[[Wiki-Links]]` and optional shared-tag bridges, gentle center gravity, velocity damping, and automatic energy settling to stay light on CPU.
- **Custom anti-aliased 60fps GDI+ rendering**: subtle dot grid, curved directed Bezier links with arrowheads (auto-separating bidirectional links), degree-scaled tag-colored nodes, hover neighborhood isolation, live amber focus-sprint progress halos, and golden **BFS Shortest Path** highlighting.
- **Direct spatial manipulation**: drag nodes live through the spring network, right-click to pin/unpin anchors, mouse-wheel zoom centered on cursor, drag background to pan, or double-click empty space to spawn a new note right there.

### Real-Time `[[Wiki-Link]]` Markdown Studio
- **Code-aware parser (`WikiLinkParser`)**: parses `[[Target Title]]`, `[[Target|Alias]]`, `[[Target#Section|Alias]]`, and inline `#tags` while cleanly ignoring fenced code blocks (`` ``` `` / `~~~`), inline code spans, Markdown headings, and hex color codes.
- **Instant topology updates**: debounced auto-save writes `.md` files to disk and rebuilds graph edges, backlinks, outgoing links, and orphan detection as you type.
- **One-click ghost link creation**: unresolved `[[New Idea]]` references appear as amber `+ Create "New Idea"` chips in the Connections bar.
- **Idea Path Finder (BFS)**: compute and highlight the shortest conceptual path between any two notes in your graph.

### Deep Focus Sprint Tracker (`FocusSprintTracker`)
- Attach **25m / 45m / 60m / custom (1–240m)** sprints directly to the active note.
- Supports **Start, Pause, Resume, Reset, and Log Early** with live progress bar + progress arc rendered around the active node on the graph.
- Tracks per-note focus minutes, daily focus totals, and consecutive daily focus streaks persisted to `.mindmesh/focus-log.json`.

### 100% Local-First Persistence & Standalone HTML Export
- Notes are stored as plain UTF-8 `.md` files with clean YAML frontmatter (`id`, `title`, `tags`, `color`, `created`, `updated`, `focus_minutes`).
- Graph positions and pinned states are stored in `.mindmesh/layout.json`.
- First launch automatically seeds a rich, interconnected **8-note starter knowledge mesh** (`DemoWorkspaceSeeder`).
- **One-click Interactive HTML Graph Export (`GraphHtmlExporter`)**: exports your graph into a completely self-contained, zero-CDN HTML5 canvas snapshot with search, node dragging, pan/zoom, and XSS-safe Markdown inspection.

---

## Architecture

The solution consists of three clean .NET 11 projects with **zero external NuGet packages** and `TreatWarningsAsErrors` enabled globally:

```text
mindmesh-studio/
├── MindMeshStudio.sln
├── Directory.Build.props                # Nullable, ImplicitUsings, TreatWarningsAsErrors=true
├── src/
│   ├── MindMesh.Core/                   # net11.0 (cross-platform: Windows, Linux, macOS)
│   │   ├── Models/                      # NoteNode, GraphEdge, FocusSession, GraphSnapshot
│   │   ├── Parsing/                     # SlugHelper, WikiLinkParser (links, tags, backlinks, BFS)
│   │   ├── Physics/                     # ForceGraphConfig, CameraTransform, ForceGraphEngine
│   │   ├── Focus/                       # FocusSprintTracker (timer, session journal, streaks)
│   │   └── Storage/                     # FrontmatterSerializer, WorkspaceRepository,
│   │                                    # DemoWorkspaceSeeder, GraphHtmlExporter
│   └── MindMesh.Desktop/                # net11.0-windows (native WinForms + custom GDI+ UI)
│       ├── Theme/                       # StudioTheme (warm obsidian), DarkWindowChrome (DWM)
│       ├── Controls/                    # GraphCanvasControl, FocusSprintWidget, NoteListControl,
│       │                                # TagPillBar, StudioButton
│       ├── Forms/                       # MainStudioForm, ShortestPathDialog
│       └── Program.cs                   # GUI entry point + headless CLI modes
└── tests/
    └── MindMesh.Tests/                  # net11.0 zero-dependency automated test suite (29 tests)
```

---

## Getting Started

### Prerequisites
- **[.NET 11 SDK](https://dotnet.microsoft.com/)** (`11.0.x`)
- Windows 10/11 (x64) to run the native `MindMesh.Desktop` GUI (`MindMesh.Core` and `MindMesh.Tests` also build and run cleanly on Linux and macOS).

### Build & Launch from Source

```powershell
git clone https://github.com/FrizenSQD/mindmesh-studio.git
cd mindmesh-studio

# Build all projects in Release mode (0 warnings, 0 external packages)
dotnet build MindMeshStudio.sln -c Release

# Launch the native desktop studio
dotnet run -c Release --project src/MindMesh.Desktop/MindMesh.Desktop.csproj
```

Or download the prebuilt `mindmesh-studio-v1.0.0-win-x64.zip` from [GitHub Releases](https://github.com/FrizenSQD/mindmesh-studio/releases), extract it, and double-click `MindMesh.Desktop.exe`.

### CLI Modes

`MindMesh.Desktop.exe` also exposes lightweight automation commands without opening a GUI window:

```powershell
# Open the GUI pointed at a custom local Markdown folder
.\MindMesh.Desktop.exe --workspace "C:\Notes\ResearchVault"

# Export the built-in 8-note demo mesh to a standalone interactive HTML snapshot
.\MindMesh.Desktop.exe --export-demo demo-graph.html

# Export any existing workspace folder to a standalone interactive HTML snapshot
.\MindMesh.Desktop.exe --export-workspace "C:\Notes\ResearchVault" vault-graph.html

# Run a headless self-verification check (parser + physics + BFS + focus + HTML export)
.\MindMesh.Desktop.exe --headless-check

# Print version or CLI usage help
.\MindMesh.Desktop.exe --version
.\MindMesh.Desktop.exe --help
```

---

## Keyboard Shortcuts & Canvas Controls

| Action | Control / Shortcut |
|---|---|
| Create new note | `Ctrl + N` or double-click empty canvas |
| Focus search bar | `Ctrl + F` |
| Force save note & layout | `Ctrl + S` |
| Fit entire graph to view | `Ctrl + 0` |
| Clear shortest-path highlight | `Esc` |
| Move node interactively | Left-drag node |
| Pin / unpin node anchor | Right-click node |
| Pan camera | Left-drag or middle-drag background |
| Zoom toward cursor | Mouse wheel |

---

## Local Workspace File Format

Each note is stored as a standard `.md` file with YAML frontmatter:

```markdown
---
id: "note-local-first"
title: "Local-First Software"
tags: [architecture, local-first, pkm]
color: "#5AD8A6"
created: 2026-11-24T03:00:00.0000000Z
updated: 2026-12-05T03:00:00.0000000Z
focus_minutes: 45
---

# Local-First Software

Connects directly to [[MindMesh Studio Hub]] and [[Zettelkasten & Wiki-Links|Zettelkasten Method]].
```

Metadata files live inside `<workspace>/.mindmesh/`:
- `layout.json` — saved node coordinates `(x, y)` and `pinned` states
- `focus-log.json` — complete history of Deep Focus Sprint sessions

---

## Running Automated Tests

```powershell
dotnet run -c Release --project tests/MindMesh.Tests/MindMesh.Tests.csproj
```

The zero-dependency test runner executes **29 tests** covering `WikiLinkParser`, `ForceGraphEngine`, `CameraTransform`, `FocusSprintTracker`, `FrontmatterSerializer`, `WorkspaceRepository`, `DemoWorkspaceSeeder`, and `GraphHtmlExporter`.

---

## License

Released under the [MIT License](LICENSE). Copyright (c) 2026 Timur Tugarin (`FrizenSQD`).
