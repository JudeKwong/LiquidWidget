# 第三方声明

本项目为 MIT 许可（见根目录 LICENSE）。随包源码与数据的来源如下。

## 1. LiquidGlass（WPF 材质库，MIT）

- 位置：`src/LiquidGlass/`
- 上游：<https://github.com/JudeKwong/LiquidGlass>
- 版权：Copyright (c) 2026 WinIslands contributors，MIT 许可全文见 `src/LiquidGlass/LICENSE.txt`
- 本地改动（仍受 MIT 约束）：
  1. 目标框架由 `net10.0-windows10.0.19041.0` 降为 `net8.0-windows`（材质库未使用 net10 专有 API）；
  2. `LiquidGlassLayer` 增加 `BackdropLuminance` / `BackdropLuminanceChanged`：对抓到的背景做稀疏亮度采样，
     供宿主切换深/浅墨色。合成器（`GlassCompositor`）、连续圆角、mip 与金标准哈希均未改动。
- 材质数学的来源（同一 MIT 许可）：

```
Atrium Desktop — https://github.com/wynter-yaxley/atrium-desktop
Copyright (c) Atrium Desktop contributors
License: MIT
```

参考的对应关系（与上游注释一致）：

| 上游文件 | 本仓库对应 |
| --- | --- |
| `native/core/render/shaders/glass.hlsl` | `src/LiquidGlass/GlassCompositor.cs` |
| `settings/Atrium.Settings/GlassPreview.cs` | 逐像素 CPU 实现与 `GlassSpec.For()` |
| `settings/Atrium.Settings/CornerProfile.cs` | `src/LiquidGlass/CornerProfile.cs` |
| `native/core/render/glass_renderer.cpp` | `src/LiquidGlass/GlassBackdrop.cs` |
| `native/core/settings.h` | `src/LiquidGlass/GlassMaterial.cs` 的 Liquid 预设 |

本项目没有使用 Apple 私有 API；「Liquid Glass」在这里仅指一种材质风格。

## 2. Open-Meteo（天气数据，CC BY 4.0）

- 接口：<https://api.open-meteo.com> 与 <https://geocoding-api.open-meteo.com>
- 许可：数据以 CC BY 4.0 提供，见 <https://open-meteo.com/en/license>
- 调用为免密钥公开接口，程序内只在启用天气小组件或修改城市时请求。

## 3. 运行时与框架

- .NET 8 / WPF（MIT，Microsoft）
- 托盘使用 Windows Forms 的 `NotifyIcon`；仅用于图标与系统菜单，不参与界面绘制。

## 4. 图标

- 应用图标与界面图标均为本项目自绘（`src/LiquidWidget/Assets/app.ico`、`Controls/IconView.cs`），
  未使用第三方图标库或素材。

## 5. Dock 与顶部菜单栏（MacDock，MIT）

- Dock 与顶部菜单栏的交互、布局和部分实现迁移自 MacDock（MIT），
  许可原文见 [licenses/MacDock-LICENSE.txt](licenses/MacDock-LICENSE.txt)。
- 本项目在此基础上做了适配：Dock / 菜单栏默认关闭，可以只预留 Dock 实际显示的高度，
  并为菜单栏加入全透明模式和与 Liquid Widget 的设置整合。
