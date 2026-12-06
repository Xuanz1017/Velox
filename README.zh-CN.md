# VELOX

[English](README.md) · **简体中文** · [Português do Brasil](README.pt-BR.md)

**Windows 游戏运行时资源编排器。**

Velox 在对局期间协同 CPU 落核、关键线程、进程优先级、电源策略与后台活动，尽量把现有硬件的性能留给当前游戏。支持逐游戏配置，并在退局后恢复改动。

**源码版本 3.3.2.0 · Windows 10 2004+ / Windows 11 · GPL-3.0-only**

[源码仓库](https://github.com/Xuanz1017/Velox) · [发布页](https://github.com/Xuanz1017/Velox/releases) · [问题反馈](https://github.com/Xuanz1017/Velox/issues) · [许可证](LICENSE) · [版权说明](NOTICE)

## 项目说明

本仓库提供 Velox 客户端源码、构建脚本与可运行的回归测试。Windows 客户端由本源码树构建，下载与发布信息以[发布页](https://github.com/Xuanz1017/Velox/releases)为准。

Velox 是基于 GPL-3.0-only 开源项目修改的分发版本。原始版权声明、许可证文本与署名保留在 [NOTICE](NOTICE) 和 [LICENSE](LICENSE) 中；当前修改与品牌由 Xx 维护。

## 功能范围

对局期间，Velox 可以：

- 降低符合条件的后台进程对游戏资源的争抢。
- 协同游戏线程落核、CPU 亲和性与进程优先级。
- 管理当前游戏的电源策略与计时器行为。
- 应用逐游戏配置，并核验设置是否实际生效。
- 在游戏退出时恢复改动，并在异常退出后尝试恢复。
- 导出诊断日志，便于排查问题。

具体功能受 Windows 版本、硬件、驱动与游戏支持情况限制。部分调优操作需要管理员权限。

## 从源码构建

环境要求：

- Windows 10 2004 或更高版本，x64。
- Windows 自带的 .NET Framework C# 编译器与 Windows PowerShell。
- Visual Studio 生成工具，包含 MSVC x64 工具与 Windows SDK（`link.exe`、`lib.exe`、`rc.exe`）。

构建脚本会通过 `vswhere` 查找工具链；`build.cmd` 也保留了环境变量入口，可指向自定义工具链脚本。

```bat
build.cmd -b prod
```

生成文件为 `build\Velox.exe`。它只导入 KERNEL32 和 mscoree，不依赖 VC 运行库；构建过程会核验实现与版本标识。

生成纯 IL 测试副本：

```bat
build.cmd -b dev build\Velox.selftest.exe --il-only
```

## 测试

运行公开回归测试：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools/Run-PublicTests.ps1
```

测试使用内存设置、受控接口或隔离进程；测试窗口保持隐藏，不启动正常应用入口。

## 目录

- `src/` — 客户端源码。
- `build.cmd` — 生产构建与测试构建入口。
- `tools/` — 构建、测试与验证脚本。
- `tests/` — 回归测试。
- `docs/` — 源码指南与开发记录。

## 许可证

Velox 以 **GPL-3.0-only** 分发。完整许可证见 [LICENSE](LICENSE)，版权与署名信息见 [NOTICE](NOTICE)。

欢迎通过 [GitHub Issues](https://github.com/Xuanz1017/Velox/issues) 反馈问题、提交建议。
