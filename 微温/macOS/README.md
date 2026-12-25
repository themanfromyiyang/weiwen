# THERMIND · macOS 本机测试版

当前源码版本为 2.9.3，已合入 [PR #1](https://github.com/themanfromyiyang/weiwen/pull/1) 的拖动、共读计时、录屏权限提示及图标修复。下方已发布的 2.9.1 安装包仍使用旧名称「微温」，不含这些修复。

适用于 macOS 14 或更新版本。本版更新了气泡和菜单的过渡动效，设置窗口也会渐显、渐隐。界面优先使用阿里巴巴普惠体 3.0，未安装时使用系统字体。安装包已在 Windows 上交叉构建，尚未在 Mac 真机验证。

[下载 Apple 芯片版](../Mac-2.9.1/Weiwen-2.9.1-osx-arm64.zip?raw=true) · [下载 Intel 版](../Mac-2.9.1/Weiwen-2.9.1-osx-x64.zip?raw=true) · [查看 SHA-256 校验值](../Mac-2.9.1/SHA256SUMS.txt)

## 安装和体验

1. 在苹果菜单中选择「关于本机」。如果芯片是 Apple M 系列，取 `osx-arm64` 包。如果处理器是 Intel，取 `osx-x64` 包。
2. 如果旧版正在运行，请先退出。将对应的 ZIP 传到 Mac 后再解压，将解压出的应用拖入「应用程序」。应用已包含 .NET 运行时。使用临时签名，无 Apple Developer ID 签名和公证。macOS 可能拦截，遇到系统安全提示请核实来源，无需关闭系统安全防护。
3. 启动后 THERMIND 在桌面右下角休眠。右键或触控板双指点 THERMIND，选「试一题」体验内置演示。演示无需读屏。单击清醒的 THERMIND 可展开五泡菜单。再次单击后收回，气泡可拖动。
4. 选「开始共读」或摇醒后，切回课程窗口，让字幕、课件或文章留在前台。首次使用允许屏幕录制权限。如果系统提示重启应用，请按提示操作。需要提前出题时，在设置点「现在提问」后再切回课程。共读时请避免打开私人内容。
5. 按住问题时只检测说话音量，首次使用需要麦克风权限。未检测到声音时可手动确认。休眠停止观察，退出请在右键设置里选择「退出 THERMIND」。
6. 在「一起学过的」查看本机记录。记录内容包括提问、待答问题、主题和共读时长。主题和问题可能包含识别出的原文。THERMIND 沿用旧版目录 `~/Library/Application Support/Weiwen` 存放学习记录和本机密钥。无需迁移或重命名该目录。没有云端同步。

## 版本范围

- 与 Windows 版共用角色渲染、软体弹簧、五泡菜单、问题动画及本机出题代码。
- 使用 ScreenCaptureKit 获取前台应用的窗口，Vision 在本机识字。约每 3 秒尝试读取一次，未授权、敏感内容或受保护视频可能无法出题。过滤不保证覆盖所有隐私内容。截图和声音不写入磁盘。
- 目前没有云端模型、语音转写、语义回应、全桌面采集和 Windows 历史记录导入。自动提问的时机和会话恢复逻辑与 Windows 版有差异。

## 构建

从 THERMIND 项目的 `macOS` 子目录，用 PowerShell 7 和 .NET 10 SDK 运行 `./package.ps1`。保留同级 `src` 和 `licenses`。脚本将可复用源码转换到 `obj/shared`，不修改 Windows 文件。输出到 `../build/Mac`，重复构建时可用 `-Output` 指定空目录。macOS 使用系统 codesign，Windows 交叉构建需要 rcodesign。使用 Node.js 验证默认输出目录中的包结构和签名页。

```powershell
node verify.cjs "../build/Mac/osx-arm64/THERMIND.app/Contents" arm64
node verify.cjs "../build/Mac/osx-x64/THERMIND.app/Contents" x64
```

请在 macOS 上执行桌面自测。先运行 `./share.ps1`，再运行 `dotnet run -- --self-test`。自测仅使用模拟内容。交叉编译及包结构检查不代替 macOS 真机启动、权限和系统签名验证。
