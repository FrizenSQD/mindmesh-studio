# Changelog

All notable changes to **MindMesh Studio** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0] - 2026-12-06

### Added
- **Interactive Force-Directed Knowledge Graph Canvas (`MindMesh.Core.Physics` & `GraphCanvasControl`)**:
  - Real-time 2D physics simulation with Coulomb repulsion, Hooke spring attraction (explicit `[[Wiki-Links]]` and optional semantic `#tag` edges), center gravity, velocity damping, and boundary clamping.
  - Smooth orthographic pan, cursor-anchored scroll zoom, node dragging, right-click pinning, double-click note creation, hover neighborhood highlighting, and one-click Fit View.
- **Bidirectional `[[Wiki-Link]]` Markdown Engine (`MindMesh.Core.Parsing`)**:
  - Parses `[[Target]]`, `[[Target|Alias]]`, section anchors (`[[Note#Heading|Alias]]`), and inline `#tags` while cleanly ignoring fenced code blocks (` ``` ` / `~~~`), inline code spans, and hex color codes.
  - Live outgoing links, backlinks, unresolved link detection, orphan discovery, degree metrics, and shortest-path traversal (BFS) across wiki-links and optional shared-tag bridges.
- **100% Local-First Markdown Workspace Persistence (`MindMesh.Core.Storage`)**:
  - Stores every note as a standard human-readable `.md` file with YAML frontmatter alongside `.mindmesh/layout.json` and `.mindmesh/focus-log.json`.
  - Ships with a curated 8-note starter knowledge mesh and sample focus history so new workspaces are interactive immediately on first launch.
- **Docked Deep Work Focus Sprint Tracker (`MindMesh.Core.Focus` & `FocusSprintWidget`)**:
  - 25 / 45 / 60-minute focus sprint presets attached directly to the active note with start, pause, resume, early completion, reflection logging, per-note time crediting, and consecutive-day streak tracking.
- **Self-Contained Interactive HTML5 Snapshot Exporter (`GraphHtmlExporter`)**:
  - Exports any workspace graph into a single zero-dependency `.html` file with an interactive pan/zoom/drag canvas, search filter, and Markdown note reader.
- **Native Windows Dark Studio GUI & Headless CLI (`MindMesh.Desktop`)**:
  - Three-pane editorial dark UI with DWM dark title bar chrome, PerMonitorV2 High-DPI support, searchable sidebar, tag pill filters, color-coded nodes, and keyboard shortcuts.
  - Non-blocking CLI commands (`--workspace`, `--export-demo`, `--export-workspace`, `--headless-check`, `--version`, `--help`) for automation and headless verification.
- **Zero-NuGet Automated Test Suite (`MindMesh.Tests`)**:
  - 29 unit and integration tests covering parsing, graph topology, physics convergence, camera/hit-testing, focus sprints, Markdown/YAML persistence, and XSS-safe HTML export.
