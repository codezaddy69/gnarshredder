# Phase 1 Smoke Test / Manual Validation Plan

## Objective
Validate that Phase 1 async startup, config loading, tool detection, and blocking project picker work end-to-end without UI hangs or errors.

## Steps
1. Build the project in Release mode.
2. Run GnarShredder.exe.
3. Verify app starts without immediate crash.
4. Check that ProjectPickerDialog appears as modal (blocks interaction).
5. Select a valid project folder (e.g., an empty directory).
6. Confirm main window appears after selection.
7. Check gnarshredder-config.json is created in installation directory with selected project path.
8. Verify Gemini and OpenCode paths are auto-detected and saved.
9. Test chat functionality briefly (send a message, check response).

## Expected Results
- No exceptions in startup.
- Config persisted correctly.
- UI responsive after startup.
- Project files load in Project tab.

## Failure Criteria
- App crashes on startup.
- Dialog doesn't block or save path.
- Config not saved or paths not detected.