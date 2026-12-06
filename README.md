# VELOX

**English** · [简体中文](README.zh-CN.md) · [Português do Brasil](README.pt-BR.md)

**A Windows game runtime resource orchestrator.**

Velox coordinates CPU placement, critical threads, process priorities, power policy, and background activity while a game is running. It is designed to make better use of the hardware you already have, with per-game settings and restoration after play.

**Source version 3.3.2.0 · Windows 10 2004+ / Windows 11 · GPL-3.0-only**

[Repository](https://github.com/Xuanz1017/Velox) · [Releases](https://github.com/Xuanz1017/Velox/releases) · [Issues](https://github.com/Xuanz1017/Velox/issues) · [License](LICENSE) · [Notice](NOTICE)

## Project status

This repository contains the Velox client source, build scripts, and runnable regression tests. The Windows client is built from this source tree. Download and release information is published on the [releases page](https://github.com/Xuanz1017/Velox/releases).

Velox is a modified distribution of a GPL-3.0-only open-source project. Original copyright notices, license text, and attribution are preserved in [NOTICE](NOTICE) and [LICENSE](LICENSE). Modifications and current branding are maintained by Xx.

## What it does

During a game session, Velox can:

- Reduce competition from eligible background processes.
- Coordinate game-thread placement, CPU affinity, and process priority.
- Manage power policy and timer behavior for the active game.
- Apply per-game profiles and verify that requested settings took effect.
- Restore changes when the game exits, and recover after an unexpected shutdown.
- Export diagnostic logs for troubleshooting.

Availability depends on Windows version, hardware, drivers, and the game. Some tuning operations require administrator rights.

## Build from source

Requirements:

- Windows 10 2004 or later, x64.
- .NET Framework C# compiler and Windows PowerShell included with Windows.
- Visual Studio Build Tools with MSVC x64 tools and a Windows SDK (`link.exe`, `lib.exe`, `rc.exe`).

The build script locates the toolchain with `vswhere`; the environment-variable hook in `build.cmd` can also point at a custom environment script for offline or non-standard toolchains.

```bat
build.cmd -b prod
```

The output is `build\Velox.exe`. It imports only KERNEL32 and mscoree and does not require a VC runtime. The build checks the implementation and version identity.

For a pure IL test build:

```bat
build.cmd -b dev build\Velox.selftest.exe --il-only
```

## Tests

Run the public regression suites with:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Run-PublicTests.ps1
```

Tests use in-memory settings, controlled interfaces, or isolated processes. Test windows stay hidden and do not start the normal application entry point.

## Repository layout

- `src/` — client source.
- `build.cmd` — production and test build entry point.
- `tools/` — build, test, and validation scripts.
- `tests/` — regression checks.
- `docs/` — source guide and development notes.

## License

Velox is distributed under **GPL-3.0-only**. See [LICENSE](LICENSE) for the full text and [NOTICE](NOTICE) for copyright and attribution details.

Bug reports and constructive discussion are welcome through [GitHub Issues](https://github.com/Xuanz1017/Velox/issues).
