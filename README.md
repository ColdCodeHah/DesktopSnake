# DesktopSnake · 桌面贪吃蛇

把 Windows 桌面图标变成贪吃蛇的轻量级小游戏。

回收站是蛇头，桌面上的 `.lnk` 快捷方式是食物。用方向键或 WASD 控制蛇在真实桌面图标网格上移动，退出后自动还原图标位置和桌面排列设置。

## 特性

- **真实桌面棋盘**：直接使用 Windows 桌面上的图标位置进行游戏，不创建额外的游戏窗口。
- **零第三方依赖**：单个 C# 源文件，使用 Windows 自带的 .NET Framework 编译器即可构建。
- **平滑移动动画**：蛇头与身体逐帧滑动，每节沿前一节的轨迹跟随转向；临墙时保留短暂转向缓冲，Explorer 响应变慢时也不会跳格。
- **两种按键方案**：方向键和 WASD 均可控制，`Esc` 退出。
- **自动恢复布局**：记录并还原原始图标位置、排列和自动对齐设置。
- **异常退出保护**：看门狗进程在主进程退出后执行恢复；再次启动程序时也会尝试恢复未完成的会话。
- **安全清理副本**：只为需要重复出现的快捷方式创建 `Snake-*.lnk` 副本，并通过 SHA-256 校验后只删除自己创建的副本。

## 运行要求

- 64 位 Windows，且系统提供 .NET Framework 4.x 与 `csc.exe`（Windows 10/11 通常已内置）。
- 使用经典桌面图标视图的 Explorer 桌面。
- 桌面上至少有一个可用的 `.lnk` 快捷方式和回收站图标。
- 程序通过 `app.manifest` 请求管理员权限。启用 UAC 时可能需要确认或输入管理员凭据。请只运行可信来源的程序。

## 快速开始

直接运行 [DesktopSnake.exe](DesktopSnake.exe)，或运行 [build.cmd](build.cmd) 重新编译后运行：

```bat
build.cmd
DesktopSnake.exe
```

> [!WARNING]
> 游戏会最小化所有窗口并临时移动真实桌面图标，请先保存当前工作。建议首次运行前备份桌面图标布局；未经数字签名的可执行文件还可能触发 Windows SmartScreen，此时可审阅源码后自行构建。

## 操作

| 操作 | 按键 |
| --- | --- |
| 向上 | `↑` / `W` |
| 向下 | `↓` / `S` |
| 向左 | `←` / `A` |
| 向右 | `→` / `D` |
| 退出并恢复桌面 | `Esc` |

游戏期间请保持桌面位于前台；切换窗口会结束游戏并触发恢复。

建议直接双击桌面上的 EXE。游戏通过零尺寸窗口接收键盘输入，所有图标仍由 Explorer 显示。若从后台工具启动时方向键无响应，请从桌面双击启动，或将 EXE 放在应用目录，通过桌面快捷方式运行。

## 调整速度与刷新间隔

修改 [Snake.cs 顶部的 GameTiming](Snake.cs#L12) 后运行 `build.cmd` 重新编译。所有时间均以毫秒为单位。

| 常量 | 默认值 | 作用 |
| --- | --- | --- |
| `CellMs` | `300` | 移动一格的耗时。改为 250 更快，改为 400 更慢。 |
| `FrameMs` | `32` | 图标位置更新间隔，约每秒 31 次。间隔越短，Explorer 刷新越频繁。 |
| `StartDelayMs` | `200` | 开局到开始移动的等待时间。 |
| `EdgeGraceMs` | `CellMs` | 到达边缘后允许转向的时间，默认跟随移动速度，也可单独填写数值。 |
| `InputPollMs` | `8` | 两次按键处理之间的最长休眠时间。 |

移动、刷新和按键处理间隔请使用正整数。开局等待和边缘缓冲可设为 0。

## 构建

在项目根目录运行：

```bat
build.cmd
```

脚本会调用 `%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`，以 x64、优化、WinForms 可执行文件模式编译，并将 `DesktopSnake.ico` 和 `app.manifest` 嵌入 `DesktopSnake.exe`。

## 工作原理

1. 启动后读取桌面图标的位置和排列标志，将当前会话保存到 `%LOCALAPPDATA%\DesktopSnake.layout`。
2. 最小化窗口并显示桌面，以回收站为蛇头、桌面快捷方式为食物，通过 Explorer 的 Shell 视图接口逐帧插值移动图标并强制重绘，让蛇身沿前一节的路径平滑滑动。
3. 按 `Esc` 或离开桌面时结束游戏，还原原始位置及排列/对齐/自动排列设置，并清理本会话创建的快捷方式副本。
4. 启动一个同程序的看门狗子进程；若主进程意外退出，子进程会继续尝试恢复桌面。

如果异常退出后图标没有恢复，请不要删除状态文件；保持 Explorer 运行并重新启动 `DesktopSnake.exe`，程序会先尝试恢复上次会话。状态文件只保存在本机，不会上传到仓库。

## 项目结构

```text
DesktopSnake/
├─ Snake.cs            # 全部游戏逻辑与桌面恢复机制
├─ build.cmd           # 使用系统自带 csc.exe 构建
├─ app.manifest        # 请求管理员权限，uiAccess 保持关闭
├─ DesktopSnake.ico    # 程序图标
├─ DesktopSnake.exe    # 当前源码的预编译版本（x64）
├─ README.md
├─ LICENSE             # MIT License
├─ .gitignore
└─ .gitattributes
```

## 参与贡献

欢迎提交 Issue 或 Pull Request。改动 `Snake.cs` 后，请先在真实桌面上验证退出、异常退出和恢复正常路径。

## 开源许可

本项目基于 [MIT License](LICENSE) 开源，Copyright (c) 2026 ColdCodeHah。
