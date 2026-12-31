<p align="center">
  <img src="docs/banner.svg" alt="ClipFlow: everything you copy, one shortcut away" width="880">
</p>

<p align="center">
  A tiny, fast, private clipboard manager for Windows. It works fully offline and needs no account.
</p>

<p align="center">
  <a href="https://github.com/iMaBoLi/CliPFloW/releases/latest"><img src="https://img.shields.io/github/v/release/iMaBoLi/CliPFloW?color=2DD4BF&label=download" alt="Latest release"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0E7490" alt="Windows 10 and 11">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-512BD4" alt=".NET Framework 4.8">
</p>

## Download

1. Get the `.exe` from [Releases](https://github.com/iMaBoLi/CliPFloW/releases/latest).
2. Run it. There is no installer and nothing else to install.

The file is not code-signed, so Windows SmartScreen may warn you. Choose **More info**, then **Run anyway**.

## Features

| | |
|---|---|
| **Capture** | Text, links, code, email addresses, phone numbers, images and files, with time and source app |
| **Library** | A timeline grouped by day, an inspector with every action, instant search, date and kind filters, three sort orders, compact rows |
| **Organize** | Pins, favorites, collections and custom categories in a resizable sidebar |
| **Paste** | Keeps HTML and rich text formatting, paste queue, quick paste slots, plain-text paste |
| **Snippets** | Reusable texts with `{date}`, `{time}`, `{datetime}` and `{clipboard}`, with a live preview |
| **Text lab** | Chain case, cleanup, line, Base64, URL, HTML, Hex and JSON tools, step by step with undo |
| **Commands** | `Ctrl+K` reaches every page, action, view, theme and recent item |
| **Quick panel** | Opens with `Win+V` at the text cursor: views by type, emoji, symbols, merge, edit before paste, transforms, QR codes |
| **Privacy** | Passwords, tokens, one-time codes and card numbers are skipped; excluded apps; private mode |
| **Data** | Optional AES-256 encryption, backup and restore with a password, complete wipe, insights |
| **Look** | Six themes, follow system, custom accent color, Windows high contrast, reduced motion |

## Shortcuts

| Action | Default |
|---|---|
| Quick panel | `Win+V` or `Ctrl+Shift+V` |
| Main window | `Ctrl+Shift+H` |
| Pause or resume capture | `Ctrl+Shift+X` |
| Paste next queued item | `Ctrl+Shift+N` |
| Quick paste 1 to 9 | `Ctrl+Alt+1` … `Ctrl+Alt+9` |

In the main window: `Ctrl+K` commands, `Ctrl+F` search, `Ctrl+B` sidebar, `Ctrl+1` to `Ctrl+5` switch pages, `Enter` copies, `Ctrl+Enter` pastes into the previous app, `Shift+Enter` pastes plain text, `Ctrl+Q` queues, `Ctrl+E` opens in Text lab, `Ctrl+P` pins, `Ctrl+D` favorites, `Del` deletes and `Ctrl+Z` brings it back.

In the quick panel: `1` to `9` paste (with an empty search), `Tab` changes the view, `Ctrl+click` or `Shift+arrows` select several to merge, `Ctrl+E` edits, `Ctrl+T` transforms, `Ctrl+Q` shows a QR code, `Shift+Enter` pastes without formatting, `Ctrl+P` pins, `Ctrl+C` copies, `Ctrl+D` deletes and `Esc` closes. Shortcuts can be changed in Settings.

## Your data

History is stored in `%AppData%\ClipFlow` (you can choose another folder). Nothing is sent over the network. Encrypted data is tied to your Windows account, so make a backup before reinstalling Windows.

## Build from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). The app targets .NET Framework 4.8, which is part of Windows 10 and 11, and uses the SQLite that Windows ships.

```
dotnet build src -c Release
```

The result is a single small file: `src/bin/Release/net48/ClipFlow.exe`.
