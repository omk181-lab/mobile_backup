# Mobile Backup Manager Guidance

- Build Phase 1 against local demo files only. Demo mode is the default; do not activate or imply real Android/MTP support.
- Keep the application copy-only. Never add source delete, move, modification, or automatic destination overwrite behavior.
- Preserve the modular boundaries: WPF/MVVM views and view models, source providers, backup and verification services, and SQLite repositories.
- Use asynchronous I/O, cancellation, bounded thumbnail loading, and persistent backup state for file workflows.
- Exclude Android system/application data intentionally, but do not blanket-exclude user media under `Android/media`.
- Do not claim files are verified unless size checks succeed and SHA-256 comparison is available and succeeds. Record verification limitations explicitly.
- Add focused automated tests for every backup or classification behavior. Tests must use temporary/generated data, never real phone data.
- Do not implement MTP until the demo backup, verification, persistence, and safety tests pass.

## Workspace Setup Status

- [x] Requirements clarified: C#, WPF, MVVM, SQLite, demo-first.
- [x] Solution and modular project skeleton created.
- [x] Demo-mode WPF shell created; actual workflow remains a later milestone.
- [x] No extension installation required for this scaffold.
- [x] Compile: solution builds cleanly; dependency audit reports no vulnerable packages.
- [x] Build and focused tests: solution builds; demo discovery, destination folder safety, verified individual/batch copy, persisted status restoration, SQLite history persistence/migration/retry, SHA-256, conflict handling, and source immutability tests pass; dependency audit is clean.
- [ ] Remaining tests: automatic batch resume, exclusions, and broader interruption/disconnection cases remain.
- [ ] Launch: not launched during this implementation step.
- [x] README and initial documentation created.
