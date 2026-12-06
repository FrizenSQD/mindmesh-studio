using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using MindMesh.Core.Models;

namespace MindMesh.Core.Storage;

/// <summary>
/// Exports a GraphSnapshot into a completely self-contained, zero-dependency interactive HTML5
/// knowledge graph snapshot with pan, zoom, node dragging, search, and Markdown reader panel.
/// </summary>
public static class GraphHtmlExporter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions SafeJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.Default,
        WriteIndented = false
    };

    public static string ExportToHtml(GraphSnapshot snapshot, string? documentTitle = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var title = string.IsNullOrWhiteSpace(documentTitle)
            ? $"MindMesh Studio — {snapshot.WorkspaceName}"
            : documentTitle.Trim();

        var payload = new
        {
            workspace = snapshot.WorkspaceName,
            generatedAt = snapshot.GeneratedAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm 'UTC'"),
            metrics = new
            {
                snapshot.Metrics.NodeCount,
                snapshot.Metrics.WikiEdgeCount,
                snapshot.Metrics.SharedTagEdgeCount,
                snapshot.Metrics.OrphanCount,
                snapshot.Metrics.TotalFocusMinutes
            },
            nodes = snapshot.Nodes.Select(n => new
            {
                id = n.Id,
                slug = n.Slug,
                title = n.Title,
                body = n.MarkdownBody,
                tags = n.Tags,
                color = NoteNode.NormalizeHexColor(n.ColorHex),
                x = Math.Round(n.X, 2),
                y = Math.Round(n.Y, 2),
                pinned = n.Pinned,
                focusMinutes = Math.Round(n.FocusMinutesLogged, 2),
                degree = snapshot.Metrics.TotalDegrees.TryGetValue(n.Id, out var d) ? d : 0,
                backlinks = snapshot.Metrics.BacklinkCounts.TryGetValue(n.Id, out var b) ? b : 0,
                outgoing = snapshot.Metrics.OutgoingCounts.TryGetValue(n.Id, out var o) ? o : 0
            }),
            edges = snapshot.Edges.Select(e => new
            {
                source = e.SourceId,
                target = e.TargetId,
                kind = e.Kind == EdgeKind.WikiLink ? "wiki" : "tag",
                label = e.Label ?? string.Empty,
                weight = Math.Round(e.Weight, 2)
            })
        };

        // JavaScriptEncoder.Default encodes '<', '>', '&', '+' safely as \u003C etc.
        var embeddedJson = JsonSerializer.Serialize(payload, SafeJsonOptions);
        var encodedTitle = WebUtility.HtmlEncode(title);
        var encodedWorkspace = WebUtility.HtmlEncode(snapshot.WorkspaceName);

        return BuildHtmlTemplate(encodedTitle, encodedWorkspace, embeddedJson);
    }

    public static void ExportToFile(GraphSnapshot snapshot, string outputFilePath, string? documentTitle = null)
    {
        if (string.IsNullOrWhiteSpace(outputFilePath))
        {
            throw new ArgumentException("Output file path must not be empty.", nameof(outputFilePath));
        }

        var fullPath = Path.GetFullPath(outputFilePath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var html = ExportToHtml(snapshot, documentTitle);
        File.WriteAllText(fullPath, html, Utf8NoBom);
    }

    private static string BuildHtmlTemplate(string encodedTitle, string encodedWorkspace, string embeddedJson)
    {
        return $$"""
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>{{encodedTitle}}</title>
  <style>
    :root {
      --bg: #111318;
      --panel: #181C24;
      --surface: #1F2430;
      --border: #2A3142;
      --text: #E9EEF5;
      --muted: #9AA5B8;
      --accent: #6EA8FE;
      --amber: #F5B971;
    }
    * { box-sizing: border-box; }
    html, body {
      margin: 0;
      height: 100%;
      background: var(--bg);
      color: var(--text);
      font-family: "Segoe UI Variable Text", "Segoe UI", -apple-system, BlinkMacSystemFont, sans-serif;
      overflow: hidden;
    }
    .layout {
      display: grid;
      grid-template-columns: 1fr 370px;
      grid-template-rows: 52px 1fr;
      height: 100vh;
    }
    header {
      grid-column: 1 / -1;
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: 0 18px;
      background: var(--panel);
      border-bottom: 1px solid var(--border);
    }
    .brand {
      display: flex;
      align-items: center;
      gap: 10px;
      font-weight: 600;
      letter-spacing: 0.2px;
    }
    .brand-dot {
      width: 10px;
      height: 10px;
      border-radius: 50%;
      background: var(--accent);
      box-shadow: 0 0 12px var(--accent);
    }
    .meta-pills {
      display: flex;
      align-items: center;
      gap: 10px;
      font-size: 12px;
      color: var(--muted);
    }
    .pill {
      padding: 4px 10px;
      border-radius: 999px;
      background: var(--surface);
      border: 1px solid var(--border);
    }
    .controls {
      display: flex;
      align-items: center;
      gap: 8px;
    }
    input[type="search"] {
      background: var(--surface);
      color: var(--text);
      border: 1px solid var(--border);
      border-radius: 6px;
      padding: 6px 10px;
      font-size: 13px;
      width: 210px;
      outline: none;
    }
    input[type="search"]:focus {
      border-color: var(--accent);
    }
    button {
      background: var(--surface);
      color: var(--text);
      border: 1px solid var(--border);
      border-radius: 6px;
      padding: 6px 11px;
      font-size: 12px;
      cursor: pointer;
    }
    button:hover {
      border-color: var(--accent);
    }
    .canvas-wrap {
      position: relative;
      overflow: hidden;
      background: radial-gradient(circle at 50% 45%, #171B24 0%, #111318 75%);
    }
    canvas {
      display: block;
      width: 100%;
      height: 100%;
      cursor: grab;
    }
    canvas.dragging { cursor: grabbing; }
    .hud {
      position: absolute;
      left: 14px;
      bottom: 14px;
      background: rgba(24, 28, 36, 0.88);
      border: 1px solid var(--border);
      border-radius: 8px;
      padding: 7px 12px;
      font-size: 12px;
      color: var(--muted);
      pointer-events: none;
    }
    aside {
      background: var(--panel);
      border-left: 1px solid var(--border);
      padding: 18px;
      overflow-y: auto;
      display: flex;
      flex-direction: column;
      gap: 14px;
    }
    .note-title {
      margin: 0;
      font-size: 20px;
      line-height: 1.25;
    }
    .tag-row {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
    }
    .tag {
      font-size: 11px;
      padding: 3px 8px;
      border-radius: 999px;
      background: var(--surface);
      border: 1px solid var(--border);
      color: var(--accent);
    }
    .note-stats {
      font-size: 12px;
      color: var(--muted);
      display: flex;
      gap: 12px;
      flex-wrap: wrap;
    }
    .note-body {
      background: #141820;
      border: 1px solid var(--border);
      border-radius: 8px;
      padding: 14px;
      font-family: "Cascadia Code", Consolas, monospace;
      font-size: 12.5px;
      line-height: 1.6;
      white-space: pre-wrap;
      word-break: break-word;
      color: #D7DFEC;
    }
    .link-section h3 {
      margin: 0 0 8px 0;
      font-size: 11px;
      text-transform: uppercase;
      letter-spacing: 0.9px;
      color: var(--muted);
    }
    .link-list {
      display: flex;
      flex-wrap: wrap;
      gap: 6px;
    }
    .link-chip {
      font-size: 12px;
      padding: 4px 9px;
      border-radius: 6px;
      background: var(--surface);
      border: 1px solid var(--border);
      color: var(--text);
      cursor: pointer;
    }
    .link-chip:hover {
      border-color: var(--accent);
      color: var(--accent);
    }
    @media (max-width: 900px) {
      .layout { grid-template-columns: 1fr; grid-template-rows: 52px 55vh 1fr; }
      aside { border-left: none; border-top: 1px solid var(--border); }
    }
  </style>
</head>
<body>
  <div class="layout">
    <header>
      <div class="brand">
        <span class="brand-dot"></span>
        <span>MindMesh Studio</span>
        <span class="pill">{{encodedWorkspace}}</span>
      </div>
      <div class="meta-pills" id="statsBar"></div>
      <div class="controls">
        <input type="search" id="searchInput" placeholder="Filter notes or #tags..." />
        <button id="fitBtn" type="button">Fit View</button>
      </div>
    </header>
    <div class="canvas-wrap">
      <canvas id="graphCanvas"></canvas>
      <div class="hud">Drag nodes • Drag background to pan • Scroll to zoom • Click a node to read</div>
    </div>
    <aside id="inspector"></aside>
  </div>
  <script id="mindmesh-data" type="application/json">{{embeddedJson}}</script>
  <script>
    (() => {
      const data = JSON.parse(document.getElementById("mindmesh-data").textContent);
      const canvas = document.getElementById("graphCanvas");
      const ctx = canvas.getContext("2d");
      const inspector = document.getElementById("inspector");
      const searchInput = document.getElementById("searchInput");
      const statsBar = document.getElementById("statsBar");

      const nodeById = new Map(data.nodes.map(n => [n.id, n]));
      let selectedId = data.nodes.length > 0 ? data.nodes[0].id : null;
      let hoveredId = null;
      let draggedNode = null;
      let panning = false;
      let lastMouse = { x: 0, y: 0 };
      let filterText = "";
      const cam = { cx: 0, cy: 0, zoom: 1.0 };

      statsBar.textContent = `${data.metrics.nodeCount} notes • ${data.metrics.wikiEdgeCount} wiki-links • ${data.metrics.totalFocusMinutes}m focus`;

      function worldToScreen(wx, wy) {
        return {
          x: canvas.clientWidth * 0.5 + (wx - cam.cx) * cam.zoom,
          y: canvas.clientHeight * 0.5 + (wy - cam.cy) * cam.zoom
        };
      }
      function screenToWorld(sx, sy) {
        return {
          x: cam.cx + (sx - canvas.clientWidth * 0.5) / cam.zoom,
          y: cam.cy + (sy - canvas.clientHeight * 0.5) / cam.zoom
        };
      }
      function nodeRadius(n) {
        return Math.min(34, 15 + (n.degree || 0) * 1.9);
      }
      function fitView() {
        if (!data.nodes.length) return;
        let minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
        for (const n of data.nodes) {
          minX = Math.min(minX, n.x); maxX = Math.max(maxX, n.x);
          minY = Math.min(minY, n.y); maxY = Math.max(maxY, n.y);
        }
        cam.cx = (minX + maxX) * 0.5;
        cam.cy = (minY + maxY) * 0.5;
        const spanX = Math.max(160, maxX - minX);
        const spanY = Math.max(160, maxY - minY);
        const w = Math.max(200, canvas.clientWidth - 160);
        const h = Math.max(200, canvas.clientHeight - 160);
        cam.zoom = Math.max(0.25, Math.min(1.4, Math.min(w / spanX, h / spanY)));
        render();
      }
      function resize() {
        const dpr = window.devicePixelRatio || 1;
        canvas.width = Math.floor(canvas.clientWidth * dpr);
        canvas.height = Math.floor(canvas.clientHeight * dpr);
        ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
        render();
      }
      function matchesFilter(node) {
        if (!filterText) return true;
        const q = filterText.toLowerCase();
        return node.title.toLowerCase().includes(q)
          || node.body.toLowerCase().includes(q)
          || (node.tags || []).some(t => t.toLowerCase().includes(q));
      }
      function neighborSet(nodeId) {
        const set = new Set([nodeId]);
        for (const e of data.edges) {
          if (e.source === nodeId) set.add(e.target);
          if (e.target === nodeId) set.add(e.source);
        }
        return set;
      }
      function render() {
        const w = canvas.clientWidth;
        const h = canvas.clientHeight;
        ctx.clearRect(0, 0, w, h);

        const activeId = hoveredId || selectedId;
        const activeNeighbors = activeId ? neighborSet(activeId) : null;

        for (const e of data.edges) {
          const s = nodeById.get(e.source);
          const t = nodeById.get(e.target);
          if (!s || !t) continue;
          const p1 = worldToScreen(s.x, s.y);
          const p2 = worldToScreen(t.x, t.y);
          const highlighted = activeId && (e.source === activeId || e.target === activeId);

          ctx.save();
          ctx.beginPath();
          if (e.kind === "tag") {
            ctx.setLineDash([4, 5]);
            ctx.strokeStyle = highlighted ? "rgba(154,165,184,0.55)" : "rgba(104,116,138,0.22)";
            ctx.lineWidth = highlighted ? 1.4 : 1;
          } else {
            ctx.strokeStyle = highlighted ? "rgba(110,168,254,0.85)" : "rgba(110,168,254,0.34)";
            ctx.lineWidth = highlighted ? 2.2 : 1.4;
          }
          ctx.moveTo(p1.x, p1.y);
          ctx.lineTo(p2.x, p2.y);
          ctx.stroke();
          ctx.restore();
        }

        for (const n of data.nodes) {
          const pos = worldToScreen(n.x, n.y);
          const r = nodeRadius(n) * cam.zoom;
          const isMatch = matchesFilter(n);
          const dimmed = (!isMatch) || (activeNeighbors && !activeNeighbors.has(n.id));

          ctx.save();
          ctx.globalAlpha = dimmed ? 0.25 : 1.0;

          if (n.id === selectedId || n.id === hoveredId) {
            ctx.beginPath();
            ctx.arc(pos.x, pos.y, r + 7, 0, Math.PI * 2);
            ctx.fillStyle = n.color + "33";
            ctx.fill();
          }

          ctx.beginPath();
          ctx.arc(pos.x, pos.y, r, 0, Math.PI * 2);
          ctx.fillStyle = n.color;
          ctx.fill();
          ctx.lineWidth = n.id === selectedId ? 2.6 : 1.4;
          ctx.strokeStyle = n.id === selectedId ? "#FFFFFF" : "#111318";
          ctx.stroke();

          ctx.font = "600 12px 'Segoe UI', sans-serif";
          ctx.textAlign = "center";
          ctx.fillStyle = "#E9EEF5";
          ctx.fillText(n.title, pos.x, pos.y + r + 16);
          ctx.restore();
        }
      }
      function renderInspector() {
        inspector.innerHTML = "";
        const node = selectedId ? nodeById.get(selectedId) : null;
        if (!node) {
          const empty = document.createElement("p");
          empty.textContent = "Click any node on the canvas to inspect its Markdown note and connections.";
          inspector.appendChild(empty);
          return;
        }

        const h2 = document.createElement("h2");
        h2.className = "note-title";
        h2.textContent = node.title;
        inspector.appendChild(h2);

        const stats = document.createElement("div");
        stats.className = "note-stats";
        stats.textContent = `Outgoing: ${node.outgoing} • Backlinks: ${node.backlinks} • Focus: ${node.focusMinutes}m`;
        inspector.appendChild(stats);

        if (node.tags && node.tags.length) {
          const tagRow = document.createElement("div");
          tagRow.className = "tag-row";
          for (const t of node.tags) {
            const el = document.createElement("span");
            el.className = "tag";
            el.textContent = "#" + t;
            tagRow.appendChild(el);
          }
          inspector.appendChild(tagRow);
        }

        const body = document.createElement("div");
        body.className = "note-body";
        body.textContent = node.body || "(Empty note)";
        inspector.appendChild(body);

        const outgoing = data.edges.filter(e => e.kind === "wiki" && e.source === node.id).map(e => nodeById.get(e.target)).filter(Boolean);
        const backlinks = data.edges.filter(e => e.kind === "wiki" && e.target === node.id).map(e => nodeById.get(e.source)).filter(Boolean);

        appendLinkGroup("Outgoing Wiki-Links", outgoing);
        appendLinkGroup("Backlinks", backlinks);
      }
      function appendLinkGroup(heading, items) {
        const sec = document.createElement("div");
        sec.className = "link-section";
        const h3 = document.createElement("h3");
        h3.textContent = `${heading} (${items.length})`;
        sec.appendChild(h3);

        const list = document.createElement("div");
        list.className = "link-list";
        if (!items.length) {
          const none = document.createElement("span");
          none.style.color = "#68748A";
          none.style.fontSize = "12px";
          none.textContent = "None";
          list.appendChild(none);
        } else {
          for (const item of items) {
            const chip = document.createElement("button");
            chip.type = "button";
            chip.className = "link-chip";
            chip.textContent = item.title;
            chip.addEventListener("click", () => {
              selectedId = item.id;
              renderInspector();
              render();
            });
            list.appendChild(chip);
          }
        }
        sec.appendChild(list);
        inspector.appendChild(sec);
      }
      function hitTest(sx, sy) {
        const w = screenToWorld(sx, sy);
        for (let i = data.nodes.length - 1; i >= 0; i--) {
          const n = data.nodes[i];
          const r = nodeRadius(n) + 6 / cam.zoom;
          const dx = w.x - n.x, dy = w.y - n.y;
          if (dx * dx + dy * dy <= r * r) return n;
        }
        return null;
      }

      canvas.addEventListener("mousedown", e => {
        const rect = canvas.getBoundingClientRect();
        const sx = e.clientX - rect.left, sy = e.clientY - rect.top;
        lastMouse = { x: sx, y: sy };
        const hit = hitTest(sx, sy);
        if (hit) {
          draggedNode = hit;
          selectedId = hit.id;
          renderInspector();
          render();
        } else {
          panning = true;
        }
        canvas.classList.add("dragging");
      });
      window.addEventListener("mousemove", e => {
        const rect = canvas.getBoundingClientRect();
        const sx = e.clientX - rect.left, sy = e.clientY - rect.top;
        if (draggedNode) {
          const w = screenToWorld(sx, sy);
          draggedNode.x = w.x;
          draggedNode.y = w.y;
          render();
        } else if (panning) {
          cam.cx -= (sx - lastMouse.x) / cam.zoom;
          cam.cy -= (sy - lastMouse.y) / cam.zoom;
          lastMouse = { x: sx, y: sy };
          render();
        } else {
          const hit = hitTest(sx, sy);
          const nextHover = hit ? hit.id : null;
          if (nextHover !== hoveredId) {
            hoveredId = nextHover;
            render();
          }
        }
      });
      window.addEventListener("mouseup", () => {
        draggedNode = null;
        panning = false;
        canvas.classList.remove("dragging");
      });
      canvas.addEventListener("wheel", e => {
        e.preventDefault();
        const rect = canvas.getBoundingClientRect();
        const sx = e.clientX - rect.left, sy = e.clientY - rect.top;
        const before = screenToWorld(sx, sy);
        const factor = e.deltaY < 0 ? 1.12 : 0.89;
        cam.zoom = Math.max(0.25, Math.min(3.5, cam.zoom * factor));
        const after = screenToWorld(sx, sy);
        cam.cx += before.x - after.x;
        cam.cy += before.y - after.y;
        render();
      }, { passive: false });

      searchInput.addEventListener("input", () => {
        filterText = searchInput.value.trim();
        render();
      });
      document.getElementById("fitBtn").addEventListener("click", fitView);
      window.addEventListener("resize", resize);

      resize();
      fitView();
      renderInspector();
    })();
  </script>
</body>
</html>
""";
    }
}
