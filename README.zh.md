# DropGlitch

[English](README.md) · [Русский](README.ru.md) · [Español](README.es.md) · **中文**

DropGlitch 是给 DJ 用的实时视觉乐器。图片、视频和几种生成的对象叠在一起。叠在上面的效果——故障、闪光、运动——跟着正在播放的音乐走。

**技术栈：** Unity 6（C#）。Windows。macOS 尚不支持。应用一次只说一种语言：俄语、英语、西班牙语或中文。语言在设置里切换。

## 现在能搭什么

一场演出是一叠对象，从后往前画。对象可以是**图片**、**球体**或**流**。图片可以和其他对象共用一帧，也可以单独用自己的静帧或视频。在图片对象上直接选择，或从图库拖到图片或图层上。每个对象有自己的图层。

一个图层就是一种效果：融化、RGB、切割、负片、对比、颗粒、闪光、点、碎裂、体积、运动或相机。效果要听音乐时，在实时频谱上拖出一段。频段是 **Bass**、**LowMid**、**HighMid**、**Treble**。几个图层可以共用同一段：按住 Shift 点它，或在打开的图层上按「连接」。范围和包络是一份。每个图层保留自己的强度。显隐可以绑到任何一个其他显隐上，在对方生效时触发，或在对方没生效时触发，对象就能轮流出现。

演出存成 `.dropglitch` 项目。图库收着拖进去的图片和视频。

## 声音从哪来

频谱是实时的：

- **麦克风** — 没有环回时用这个输入
- **系统** — 在 Windows 上，通过 WASAPI 环回读取机器输出

采到的信号在应用里是静音的，所以不会再放出去。

## 运行

当前发布版只在 Windows 上运行。声音来自输出：送到扬声器或耳机的同一路。macOS 尚不支持。其余的很快会补上。现在可以先在 Windows 上玩。

解压发布包，运行 `DropGlitch.exe`。放任何声音，频谱条应该会动。输出设备换了的话，按**声音**。

从项目里运行：

1. 在 Unity Hub 里 **Open** `DropGlitch` 文件夹。项目使用 Unity **6000.7**。
2. 菜单 **DropGlitch → Play Spectrum Demo**，或打开 `Assets/Scenes/SpectrumDemo.unity` 再按 **Play**。
3. 看 **Game** 视图。系统若询问麦克风，允许它。
4. 放音乐，或在机器旁边出点声。频谱条应该会动。

### Windows

应用直接读取默认输出设备（WASAPI 环回）：送到扬声器或耳机的同一路声音。放任何声音，频谱条都应该动。输出设备换了的话，按**声音**。

## 会话日志

每次启动写自己的文件。调试开着时，日志记下每一个动作：打开文件、图层、频谱上的频段、滑杆、项目。错误会和导致它的那些动作写在一起。

文件在应用数据目录下的 `Logs` 文件夹里。

- Windows：`%USERPROFILE%\AppData\LocalLow\DropGlitch\DropGlitch\Logs`
- macOS：`~/Library/Application Support/DropGlitch/DropGlitch/Logs`

文件名是 `session-YYYY-MM-DD_HH-mm-ss.log`。启动时 Unity 控制台也会打印同一路径。超过一天的文件会在下次启动时删掉。

调试结束后，把 `Assets/Scripts/SessionLog.cs` 里的 `ErrorsOnly` 设为 `true`。文件里就只留错误，每条错误仍然带着导致它的动作。

## 结构

| 路径 | 是什么 |
|------|--------|
| `Assets/Scripts/SpectrumDemoBootstrap.cs` | 启动与输入模式 |
| `Assets/Scripts/DropGlitchAppUI.cs` | 演出界面：对象、图层、图库、项目、设置 |
| `Assets/Scripts/BassGlitchVideo.cs` | 图片、视频和效果叠层 |
| `Assets/Scripts/GlitchEffectSet.cs` | 对象、图层，以及频段如何驱动效果 |
| `Assets/Scripts/ShellField.cs` | 球体 |
| `Assets/Scripts/FlowField.cs` | 流 |
| `Assets/Scripts/SystemAudioCapture.cs` | 麦克风 |
| `Assets/Scripts/WasapiLoopbackTap.cs` | Windows 系统声音 |
| `Assets/Scripts/ExternalLevelsReader.cs` | macOS tap 或 WASAPI 的电平 |
| `Assets/Scripts/AudioSpectrumAnalyzer.cs` | FFT 分成频谱条和频段 |
| `Assets/Scripts/UiText.cs` | 玩家能看到的每一句 |
| `Assets/Scripts/SessionLog.cs` | 会话日志 |
| `Assets/Scenes/SpectrumDemo.unity` | Play 启动的场景 |

## 路线图

### 下一步

**序列与过渡。** 把一连串画面排好，并定好从一个画面到下一个画面的过渡。

**条件。** 规则可以根据其他图层禁止某个图层，条件也可以组合。规则要覆盖两种情况：

- 图层 2 显示时，图层 1 保持隐藏
- 图层 3 和图层 4 同时显示时，图层 1 保持隐藏

### 计划中

**3D 场景。** 指定一个场景对象，把 3D 模型放到这个场景上，再给模型加效果。

**MIDI。** 连接 MIDI 设备，用它驱动效果。

**实时来源。**

- 把摄像头画面当作一个对象。
- 把麦克风当作演出时选定的输入。现在没有环回时，它已经是输入。
- 从 Rekordbox、Serato 这类 DJ 软件里采集声音。

### 以后

**AI 代理。** 贴入一个令牌，通过使用该令牌的代理来控制效果。

**灯光。** 接入灯光设备，让它们和演出的其余部分保持同步。
