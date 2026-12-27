# Roadmap: SystemWidget

- **Schema Version**: 1.0
- **Progress**: 4 / 8 tasks (50%)
- **Updated**: 2026-12-27T00:59:00+02:00

## Tasks Overview

| ID | Phase / Milestone | Task | Status | Priority | Agent | Dependencies |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| TASK-001 | PHASE-1 / M1.1 | Implement Core WPF Hardware Monitor Widget | `COMPLETED` | CRITICAL | DEVELOPMENT_AGENT | — |
| TASK-002 | PHASE-1 / M1.1 | Add Total System Power Consumption Card | `COMPLETED` | HIGH | DEVELOPMENT_AGENT | TASK-001 |
| TASK-003 | PHASE-1 / M1.2 | Add Block/Parameter Visibility & Tile Reordering | `COMPLETED` | HIGH | DEVELOPMENT_AGENT | TASK-002 |
| TASK-004 | PHASE-1 / M1.2 | Add Windows Autostart via Task Scheduler | `COMPLETED` | HIGH | DEVELOPMENT_AGENT | TASK-003 |
| TASK-005 | PHASE-2 / M2.1 | Consolidate Publish Output & Build Script | `READY` | MEDIUM | DEVELOPMENT_AGENT | TASK-004 |
| TASK-006 | PHASE-2 / M2.1 | Initialize Git Repository & .gitignore | `READY` | MEDIUM | DEVELOPMENT_AGENT | TASK-004 |
| TASK-007 | PHASE-2 / M2.2 | Add Unit Tests for Settings & Power Logic | `NOT_STARTED` | MEDIUM | QA_AGENT | TASK-006 |
| TASK-008 | PHASE-2 / M2.2 | Modularize MainWindow into UserControls | `NOT_STARTED` | LOW | DEVELOPMENT_AGENT | TASK-007 |

## Dependency Graph

```mermaid
flowchart TD
  TASK_001["TASK-001: Implement Core WPF Hardware Monitor Widget (COMPLETED)"]
  TASK_002["TASK-002: Add Total System Power Consumption Card (COMPLETED)"]
  TASK_003["TASK-003: Add Block/Parameter Visibility & Tile Reordering (COMPLETED)"]
  TASK_004["TASK-004: Add Windows Autostart via Task Scheduler (COMPLETED)"]
  TASK_005["TASK-005: Consolidate Publish Output & Build Script (READY)"]
  TASK_006["TASK-006: Initialize Git Repository & .gitignore (READY)"]
  TASK_007["TASK-007: Add Unit Tests for Settings & Power Logic (NOT_STARTED)"]
  TASK_008["TASK-008: Modularize MainWindow into UserControls (NOT_STARTED)"]
  TASK_001 --> TASK_002
  TASK_002 --> TASK_003
  TASK_003 --> TASK_004
  TASK_004 --> TASK_005
  TASK_004 --> TASK_006
  TASK_006 --> TASK_007
  TASK_007 --> TASK_008
```
