# Demo Testing Plan

The test project targets generated fixtures in temporary directories. It must not depend on a connected phone or personal files.

Before Phase 1 is considered complete, cover discovery, image thumbnail and preview handling, video/document metadata, folder creation, individual and bulk copy, duplicate naming, source immutability, size and SHA-256 verification, cancellation/resume, disconnection, persistence, exclusions, Unicode paths, and accurate final status reporting.

Most backup workflows are not implemented yet, so the current focused tests do not represent complete Phase 1 coverage. Do not describe Phase 1 as complete until the required behavior tests exist and pass.

Current focused tests verify demo fixture discovery and video entries retaining the original full source path without image thumbnails/previews; creating child destination folders while rejecting duplicate/path-like names; deleting only empty destination subfolders; verified single-file and two-file batch copy; and SQLite history persistence after reopening the repository. The batch test navigates away from the source folder and back to confirm verified statuses are restored. Copy tests compare bytes, size, and SHA-256, confirm source bytes and timestamps remain unchanged, count filename conflicts, and ensure existing destination files are retained with a numbered alternative name. SQLite tests verify failed records contain no verification values, legacy databases migrate without losing records, the history view model summarizes statuses, and retrying an eligible failed record appends a verified attempt without replacing the failure. The destination root and paths escaping configured roots are rejected.
