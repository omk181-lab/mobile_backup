# Mobile Backup Manager

Phase 1 is a Windows WPF application scaffold for a local-file demo. Demo mode is the default; real Android/MTP support is not implemented or enabled. The application is designed as a copy-only tool and must never delete, move, or modify source files.

## Requirements

- Windows 10/11
- .NET 10 SDK (or a newer SDK that can target .NET 10)
- .NET 10 Desktop Runtime to launch the WPF app and run its test host
- Visual Studio Code or Visual Studio

The solution targets `net10.0-windows`. The .NET 10 SDK and Desktop Runtime are available in the current environment.

## Build and run

From the solution root:

```powershell
dotnet restore .\MobileBackupManager.sln
dotnet build .\MobileBackupManager.sln
dotnet run --project .\src\MobileBackupManager\MobileBackupManager.csproj
dotnet test .\MobileBackupManager.sln
```

## Current scaffold

- Modular solution and test project.
- Dark WPF organizer shell with source, preview-grid, and destination panes.
- Persistent demo-mode indicator and real-device support marked off.
- Demo source and destination directory structure under `DemoData`.
- SQLite native bundle pinned to 2.1.14; dependency audit reports no vulnerable packages.
- Synthetic demo illustrations and a text fixture are generated in the build output on first organizer load.
- Source-folder navigation, file-type filtering, thumbnail display, and selected-image preview are connected to local demo storage.
- Video selection opens the complete original source file in the organizer player with play/pause and seeking. No short preview clip, trimming, transcoding, or source modification is used; playback depends on Windows codecs for that file's format.
- Destination folders are loaded from the local demo destination. Users can create a child folder under the selected folder and delete an empty subfolder after confirmation; the destination root and non-empty folders are protected.
- The selected demo file can be copied to the selected destination folder. The copy is staged in a temporary destination file, checked for size and SHA-256 equality, then published without overwriting existing files.
- Multiple files can be selected with Ctrl/Shift and copied sequentially after confirming count, total size, destination, already-verified count, and potential filename conflicts.
- Successful and failed per-file copy outcomes are stored in SQLite at `%LOCALAPPDATA%\MobileBackupManager\demo-backup-history.db`.
- Organizer status is restored from the latest SQLite attempt when a source folder is opened again. `VERIFIED` is restored only when the current source size matches the saved record, saved source/destination hashes match, and the destination file still exists at the recorded size.
- The History navigation opens a persisted record browser with source/destination paths, sizes, both hashes, status, timestamps, and error details. Failed records with a saved destination can be retried after confirmation; retries create a new history attempt instead of replacing the original.
- Existing history databases are migrated to store the destination folder while preserving older records.
- Eighteen focused tests cover synthetic fixtures/video source paths, destination folder safety, verified individual/batch copying, source immutability, filename conflict handling, history persistence, retry, and schema migration.

Folder renaming, video/document previews, content-based duplicate detection, automatic resume of interrupted batches, and the broader safety test suite are not implemented yet. Do not treat this increment as a completed backup application or production-ready software.

Deleting a folder applies only to the local demo backup destination. The app asks for confirmation, refuses the destination root, and currently deletes empty folders only. Source folders are not wired to any deletion operation.