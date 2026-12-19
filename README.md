# Liquid Widget · Windows 桌面小组件

四张常驻桌面的玻璃卡片 + 一个玻璃控制中心。窗口最底层直接抓取它背后的桌面，
做真实的折射、色散与边沿高光——拖动卡片时，壁纸和后面的窗口会真的在玻璃边沿弯折，
而不是给界面自己加一层模糊。

> 版本 **1.0.0** · Windows 10 2004+（19041+）· WPF / .NET 8

## 功能

| 小组件 | 内容 |
| --- | --- |
| 时钟 | 大号时间（可开秒）、日期与星期、今日进度 |
| 系统监控 | CPU / 内存 / 磁盘占用，网络上下行速率与 60 秒折线，开机时长 |
| 天气 | 当前温度、体感、高低温和未来四小时（Open-Meteo，免密钥） |
| 便签 | 可编辑文本，自动保存到本地 |

- **玻璃控制中心**：小组件 / 外观 / 通用三页；开关、滑杆、分段栏、按钮全部为玻璃质感
- **三套视觉搭配**：晶莹通透（默认）、自然融合、低调微光；可再用滑杆自定义模糊、折射、边沿、高光、色散
- **自适应墨色**：玻璃会采样背后画面的亮度，亮背景自动压深色字、暗背景压白字，滑杆调参时文字始终清楚
- **桌面层 / 始终置顶**：默认待在桌面层，需要时常驻最前可在「通用」里打开
- **托盘常驻 + 单实例**：再次启动会把控制中心叫出来；支持开机自启
- **一键回退**：抓屏失败（远程桌面、DRM 内容等）时自动切到不透明外观，不留半透明残影

## 运行

下载：<https://github.com/JudeKwong/LiquidWidget/releases/latest>

- 安装版：`Liquid Widget-1.0.0-windows-x64-installer.msi`
- 便携版：`Liquid Widget-1.0.0-windows-x64-portable.exe` / `Liquid Widget-1.0.0-windows-arm64-portable.exe`

首次启动会打开控制中心，四张卡片默认排在主屏右侧。关闭控制中心不会退出程序，
从托盘图标（或再启动一次 exe）可以重新打开。

操作：

- 拖动卡片**空白处**移动窗口；右键卡片回到控制中心
- 托盘菜单：打开控制中心 / 显示全部小组件 / 隐藏全部小组件 / 退出
- 设置存于 `%AppData%\Liquid Widget\settings.json`（个人数据，不随发布包分发）

## 构建

需要 .NET 8 SDK（或更高版本）与 Windows SDK；本仓库不依赖 NuGet 第三方包。

```powershell
dotnet build LiquidWidget.sln -c Release
dotnet run --project src\LiquidWidget

# 便携版（单文件，自包含）
dotnet publish src\LiquidWidget -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o build\publish-x64

# 安装包（需要 WiX 5：dotnet tool install --global wix --version 5.0.2）
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -Version 1.0.0
```

自检（不打开窗口，直接跑基准渲染）：

```powershell
src\LiquidWidget\bin\Release\net8.0-windows\LiquidWidget.exe --selftest
# golden hash : 09268A4DD95E087A65E4130C68B001BE6A427908A4B26D1144015B6F6B53B7FB
# SELFTEST OK
```

界面结构自检（渲染每个窗口的 PNG + 视觉树文本，供排版回归）：

```powershell
LiquidWidget.exe --diagnose .\out\ui [--page 0|1|2]
```

## 液态玻璃怎么落地的

```
┌──────────────────────────── 每个窗口 ────────────────────────────┐
│ 内容层：自绘玻璃控件（薄膜 + 亮边 + 顶部镜面高光 + 弹簧手感）      │
│ 对比薄膜：随背后亮度在黑色 18% / 白色 32% 之间切换                 │
│ 抓屏层：LiquidGlassLayer（真实桌面折射 / 色散 / 边沿高光）         │
│ 回退底：不透明深色卡面（抓屏不可用时）                             │
└──────────────────────────────────────────────────────────────────┘
```

1. **真折射只在窗口最底层**。`LiquidGlassLayer` 抓取窗口背后的桌面并逐像素合成；
   窗口通过 `WDA_EXCLUDEFROMCAPTURE` 从捕获里挖掉，否则会把自己折进去（材质库文档第 9 条坑）。
2. **同一窗口不叠第二层抓屏玻璃**。内层按钮、开关、滑杆、卡片用的是玻璃膜画法
   （`GlassDraw`：薄膜、1px 亮边、顶部高光、底部内阴影）。两层抓屏玻璃会互相折射，越折越花。
3. **文字对比不靠运气**。`LiquidGlassLayer` 增加了一个本地扩展 `BackdropLuminance`
   （中心区域稀疏采样，合成器与金色哈希未改动）；控制中心/卡片据此在 260ms 内切换墨色。
4. **手感与材质分离**。弹簧只驱动位移与形变，材质参数从不逐帧改动：

   | 场景 | ω / ζ |
   | --- | --- |
   | 按钮按压鼓起 | 28 / 0.78 |
   | 轻点回弹（鼓起过 71% 后） | 20 / 0.59 |
   | 分段栏跟手 / 吸附 | 39 / 0.86 → 17.8 / 0.85 |
   | 滑块拖动 | 55 / 0.92 |
   | 开关松手 | 27 / 0.82 |

   系统「显示动画」关闭时直接到位，只保留颜色与选中态反馈。
5. **三套搭配**（与材质库文档的配方一致）：

   | 搭配 | Highlight | Refraction | Edge | Blur | Dispersion |
   | --- | --- | --- | --- | --- | --- |
   | 自然融合 | 0.62 | 26 | 22 | 0.50 | 0.30 |
   | 低调微光 | 0.45 | 14 | 14 | 0.70 | 0.10 |
   | 晶莹通透（默认） | 0.95 | 34 | 26 | 0.10 | 0.40 |

   桌面卡片是常驻玻璃，所以「按住才显现」落在这里表现为：按钮按压时才抬起高光；
   卡片的差别主要在反光、模糊与边沿强度。色散只在模糊 < 0.25 时可见（合成器只在不模糊的通道做色散）。

## 目录

```
LiquidWidget/                 工程目录（代码标识沿用 LiquidWidget）
  src/
    LiquidGlass/              液态玻璃材质库（MIT，随包源码；net8.0-windows + 亮度/刷新率扩展）
    LiquidWidget/             WPF 应用
      Controls/             玻璃按钮、开关、滑杆、分段栏、选项卡、进度条、折线、图标
      Widgets/              四个小组件窗口
      Shell/                玻璃外壳、控制中心、托盘、窗口管理
      Services/             系统采样、天气
      Core/                 弹簧、墨色、设置、材质配方
      Diagnostics/          --diagnose 自检
  installer/                WiX 安装包定义与构建脚本（x64 MSI）
  docs/VERIFICATION.md      实测环境与验收记录
  CHANGELOG.md              版本记录
  releases/<版本>/           本地最小产物（便携版文件夹）
```

## 性能（本机实测）

测试环境：Ryzen 7 3700X / Windows 10.0.26100 / 2560×1440 @100% / 桌面壁纸为动态画面（最不利情况）。

| 场景 | 占用 |
| --- | --- |
| 四张卡片常驻 | ≈ 9–10% 单核 |
| 四张卡片 + 控制中心（整窗 520×612 玻璃） | ≈ 23% |
| 全部隐藏、仅托盘 | ≈ 0% |

- 卡片静止时 10fps、控制中心 1.25fps（失焦降到 0.25fps）；拖动/激活后 700ms 内切 60fps 快速模式。
- 单帧合成：卡片 2–3ms，控制中心 10–11ms；大头是 `BitBlt` 抓屏（控制中心一帧约 25ms）。
- 静态壁纸、静止窗口时，抓屏哈希会跳帧，占用显著低于上表。

## 已知限制

- **截图里是洞**：真实折射的前提是把窗口排除出屏幕捕获，所以系统截图/录屏/会议共享里
  这些卡片是透明的。想被录进去，可在「通用」关闭「排除出屏幕捕获」，此时改用不透明外观。
- **桌面层不是 Rainmeter 那种壁纸层**：卡片是普通窗口，`Win+D` 会一起最小化；
  需要始终可见请打开「始终置顶」。
- **多显示器**：默认落点与位置钳制按主屏工作区计算；跨屏拖动能记住坐标，但不会主动适配副屏。
- **大面积玻璃有代价**：控制中心是 520×612 的整块玻璃，背后是动画视频时合成开销会上升；
  静态桌面只做抓屏+哈希跳帧，几乎不耗 CPU。远程桌面/DRM 内容抓不到时自动回退不透明底。
- **托盘菜单是系统原生样式**：NotifyIcon 的右键菜单不属于应用内元素，无法玻璃化。
- 天气需要联网，失败时保留上一次数据并可点击重试；城市默认北京，可在「通用」修改。

## 第三方与许可

- 本项目代码：MIT（见 [LICENSE](LICENSE)）
- 液态玻璃材质库：LiquidGlass（MIT，WinIslands contributors），材质数学移植自 Atrium Desktop（MIT）
- 天气数据：Open-Meteo（CC BY 4.0，https://open-meteo.com）
- 图标为自绘矢量，未引入图标库

完整声明见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
