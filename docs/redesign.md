# ClipFlow redesign: audit, design and plan

Spec: [`WORKS.md`](../WORKS.md). That file asks for the work to be carried out directly, so this is not waiting for approval.

## Audit

WPF on .NET Framework 4.8. Entry point `App.xaml.cs`; SQLite storage in `Core/Database*`; Windows integration in `Services/` (clipboard listener, hotkeys, Win+V hook, tray, paste).

Problems in the current interface:

- Six separate windows (history, settings, statistics, templates, text tools, multi paste) with no shared navigation.
- History filters, collections and categories are hidden in one popup.
- Actions are a row of unlabeled icons, so they are hard to discover and have no visible shortcuts.
- Delete cannot be undone.
- Styles are partly XAML, partly set in code, with colors split across three places.

## Approaches

1. **One workspace window with in-window pages** (chosen). One place to learn, one component set, keyboard navigation across everything.
2. Keep separate windows and restyle them. Cheaper, but `WORKS.md` rules it out.
3. Move to WinUI 3. Native look, but it needs a large runtime and drops Windows 10 simplicity.

## Design

- **Subject:** a running record of what you copied. The list is a timeline grouped by day, and each kind of content has its own color on the row's edge. That color is the one memorable element; everything else stays quiet.
- **Shell:** custom title bar with a command search (`Ctrl+K`), collapsible and resizable sidebar, pages for Library, Snippets, Text lab, Insights and Settings.
- **Library:** timeline, resizable inspector with labeled actions and their keys, paste queue as a tray under the list.
- **Quick panel:** type rail on the left, list, action bar with key hints.
- **Themes:** Ink, Paper, Midnight, Moss, Plum, Sky, follow Windows, custom accent.
- **Type:** Segoe UI Variable. It ships with Windows, keeps the file small and renders Persian well.
- **Mark:** the two-sheet logo stays, in the accent color.
- Data formats, database and settings stay compatible.

## Plan

1. Theme engine, design tokens, component styles (`Services/ThemeService.cs`, `Themes/Styles.xaml`).
2. Shell and Library (`Views/MainWindow*.cs`).
3. Snippets, Text lab, Insights, Settings as pages (`Views/Pages/`).
4. Command palette, undo, first-run introduction.
5. Quick panel.
6. Motion and Windows integration.
7. Code review and README.

Each step is one commit on `main` and must build. By the owner's instruction no tests are written or run, so behavior on screen is not verified.
