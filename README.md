# THERMIND（原微温）

**看完一段课，试着把它讲给 THERMIND 听。**

THERMIND 是一个住在桌面角落的学习搭子。你看带字幕的视频、读文章或翻课件时，它会跟着读。等到一个适合停下来的时刻，它从头顶冒出一个问题，邀请你用自己的话解释刚学到的内容。

[下载 Windows 版](微温/THERMIND.exe?raw=true) · [Windows 使用说明](微温/使用说明.md) · [Mac · Apple 芯片](微温/Mac-2.9.1/Weiwen-2.9.1-osx-arm64.zip?raw=true) · [Mac · Intel](微温/Mac-2.9.1/Weiwen-2.9.1-osx-x64.zip?raw=true)

![THERMIND 从头顶冒出问题，鼠标悬停展开文字，按住气泡讲解后气泡散开](微温/preview/THERMIND-question.gif)

Mac 源码已合入 [PR #1](https://github.com/themanfromyiyang/weiwen/pull/1) 的修复。上方 Mac 下载链接仍为 2.9.1，未包含该修复。详情见 [Mac 构建说明](微温/macOS/README.md)。

## THERMIND 实验版

当前 Windows 实验版采用手动推进。片尾回顾、估分和简评由参与者点「下一步」，测验手动交卷，课间点「直接开始」。系统仍按学习情境自动发送邀请并记录实际用时。

[下载 Windows 实验程序](微温/THERMIND%20实验版.exe?raw=true) · [运行说明与试跑流程](微温/Experiment/README.md) · [实验员控制台预览](微温/preview/THERMIND实验版-实时控制台.png)

实验版包含学习端、实验员控制台和本地数据记录。六支课程视频需另行配置，目录和文件名见 [LabMaterials.cs](微温/Experiment/LabMaterials.cs)。源码包含测验答案，请勿将仓库链接作为被试入口。

## 先试一题

Windows 10 / 11 x64 需要 .NET Framework 4.8。下载后直接运行 `THERMIND.exe`，无需安装。**演示用的是内置问题，不读屏，也不需要 API 密钥。**

1. **摇醒它。** 右键点 THERMIND，选「试一题」。按住脑袋，大幅、快速地来回摇至少两趟，看到「醒啦，松开我吧」再松手。
2. **等一颗气泡。** 大约 6.5 秒后，第一颗问题气泡会冒出来。鼠标停在上面就能读题，移开后它会继续漂浮。
3. **讲给它听。** 按住气泡说话，松手后 THERMIND 会点头，气泡随之散开。演示会在按住时打开麦克风，只在本机检测音量，不判断答案对错。

想换成自己的内容，打开文章、课件或带字幕的视频，再到设置里点「开始共读」。默认跟读前台窗口。想马上试试，可以点「现在提问」。

## 一起学的时候

**快要提问时，热量会聚到头顶。** THERMIND 的手脚渐渐变凉，额头开始发红。默认的「看时机」模式会先跟读至少一分钟，再等合适的停顿。你可以继续看课，等方便时再把鼠标移到问题上。

**问题可以先留着。** 桌面上最多同时漂着五颗问题气泡。如果新内容把两道待答题联系起来，THERMIND 可能把它们合成一个新问题。选「休眠」会停止读屏，收好未答气泡，下次摇醒还能接着讲。

**单击 THERMIND，打开五颗气泡组成的菜单。** 问题会随菜单展开逐渐淡出，收起时重新浮现。中途再点一次，菜单会从当前位置反向运动。抓住 THERMIND 的手脚提起来，还能看到身体随重心摆动，松手后轻轻回弹。

![三颗待答气泡淡出，五颗菜单气泡从头顶展开，再沿原路收回，待答气泡重新浮现](微温/preview/THERMIND-气泡菜单.gif)

换课时选「开始新学习」。想回顾之前的课程，打开「一起学过的」，点开记录即可查看笔记和待答题。只有点「继续一起学」才会切换课程。视频需要自行打开，共读时长不代表播放位置。

## THERMIND 能听懂回答吗？

Windows 版默认在本机识字和检测音量。想让 THERMIND 复述你的解释、举个反例或再追问一次，可以在设置中选择 **OpenAI API**，填写密钥并勾选「语义回应」。保存后摇醒 THERMIND，在本轮新题上看到「按住说 · 松手上传录音」时才会使用这项功能。

[查看设置界面](微温/preview/THERMIND-设置.png) · [查看 THERMIND 的复述示例](微温/preview/THERMIND-语义回应.png) · [查看热力变化](微温/preview/THERMIND-热力变化.png)

| Windows 模式 | 哪些数据会发给配置的服务 |
| --- | --- |
| 本机共读、内置演示 | 不上传屏幕内容或录音。 |
| 云端共读 | 发送课程文字、笔记和相关画面。勾选「读屏只发文字」后不发送截图。 |
| 云端共读并开启语义回应 | 松手后还会上传有声音的录音进行转写，再结合问题、转写和课程笔记生成回应。文字读屏选项不限制录音上传。 |

云端请求可能计费。语义回应需要接口支持 `gpt-transcribe` 和 Responses API。**处理私人内容前，请先让 THERMIND 休眠。**

Windows 学习记录可能包含屏幕识别文字。记录使用当前用户的凭据加密，保存在 `%LOCALAPPDATA%\WeiWen\sessions.bin`，不含截图或录音。回答转写默认不保存，可在「一起学过的」顶部开启。

## macOS 14 及以上 · 2.9.1 测试版

在苹果菜单中打开「关于本机」，根据芯片或处理器选择安装包。

| 你的 Mac | 下载 |
| --- | --- |
| Apple 芯片（M 系列） | [微温 2.9.1 · ARM64](微温/Mac-2.9.1/Weiwen-2.9.1-osx-arm64.zip?raw=true) |
| Intel 处理器 | [微温 2.9.1 · x64](微温/Mac-2.9.1/Weiwen-2.9.1-osx-x64.zip?raw=true) |

[查看 SHA-256 校验值](微温/Mac-2.9.1/SHA256SUMS.txt)。在 Mac 上解压后将「微温.app」拖入「应用程序」。右键点微温，选择「试一题」可体验内置演示。

现有安装包仅支持本地提问，暂不支持语音转写、语义回应和 Windows 记录导入。安装包使用临时签名，未经 Apple 公证和 Mac 真机验证，系统可能拦截启动。详见 [Mac 使用说明和构建方法](微温/macOS/README.md)。

## 界面字体

Windows 版和 macOS 版优先使用 **阿里巴巴普惠体 3.0**。想让界面与动图一致，可以从[阿里巴巴字体官网](https://www.alibabafonts.com/)安装常规和粗体字重，再重新打开微温。程序不附带字体文件，未安装时会使用系统字体。

## 从源码构建

准备 PowerShell 7、Visual Studio 或 .NET SDK 中的 Roslyn 编译器、.NET Framework 4.8 开发人员包和 Windows SDK。物理效果对比还需要 MSVC x64 C++ 工具。以下命令分别从仓库根目录执行。如果 Roslyn 安装在自定义目录，可在主程序构建命令末尾加上 `-Compiler "完整路径\csc.exe"`。

| 项目 | 命令 |
| --- | --- |
| [THERMIND 主程序与测试](微温/) | `pwsh -File ./微温/build.ps1 -Test` |
| [THERMIND 实验版](微温/Experiment/) | `pwsh -File ./微温/Experiment/Build.ps1` |
| [悬空下垂预览](微温-悬空下垂预览/) | `pwsh -File ./微温-悬空下垂预览/build.ps1` |

[物理效果对比](微温-物理效果对比/预览说明.md) 提供 Jello Physics 和 XPBD 两种模拟方式。运行以下命令生成「试玩」目录，启动其中的微温双版预览程序，并保留同目录的 DLL。

```powershell
Set-Location ./微温-物理效果对比
New-Item -ItemType Directory -Force -Path build | Out-Null
./package.ps1
```

第三方许可见 [Jello Physics 许可](微温/licenses/Jello-Physics.txt) 和 [物理对比依赖目录](微温-物理效果对比/vendor/)。
