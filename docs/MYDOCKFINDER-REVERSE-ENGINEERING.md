# MyDockFinder Dock / 菜单栏反编译记录

本记录对应机器上已安装的 Steam 版 MyDockFinder。目标是确认 Dock 与顶部菜单栏
（MyFinder）的窗口结构、默认参数和交互入口，然后在 LiquidWidget 中做独立实现。
分析使用本机安装副本，不修改原程序、不绕过授权或保护机制。

## 样本

| 项 | 值 |
| --- | --- |
| 安装目录 | `D:\SteamLibrary\steamapps\common\MyDockFinder` |
| 主程序 | `Dock_64.exe`，1.19.1.0，x64 PE，11,704,040 B |
| SHA-256 | `F7CC483E68142A42C116A3159C0EDCC040784C63BEE02BD6077BCB4EC8E734FF` |
| 分析工具 | angr 10.0.10（CFGFast + Decompiler）、Capstone 5.0.9、pefile |
| 分析副本 | `%TEMP%\mdf-analysis\MyDockFinder`（只关闭了副本中的 `hidetaskbar` / `UiAccessRun`） |

`Dock_64.exe` 是原生 C++ 程序，`.text` 约 7.3 MB；`.pdata` 有 30,978 个函数范围。
没有符号表，但保留了可用的 RTTI 名，能看到 `MyDockBar`、`MyFinderBar`、`FinderBtn`、
`DockSet` 等类及 `Ico_Big_scale`、`Ico_Small_scale`、`DrawBg_Theme`、`DrawBg_Com`、
`DrawLeftMenu`、`DrawTime`、`DrawWeather`、`DrawBattery`、`CreateMenu_Wifi` 等方法名。

## 隔离启动观察

在隔离副本里启动 `Mydock.exe` 后，`Dock_64.exe` 创建了下列可见顶层窗口：

| 窗口类 | 屏幕矩形（2560×1440） | 尺寸 |
| --- | --- | --- |
| `MyDockAPP` | (0, 1176) → (2560, 1445) | 2560×269 |
| `MyFinderApp` | (0, 28) → (2560, 52) | 2560×24 |

同时存在 `MyDockMenu`、`MyFinderVoltip`、`MyDockLaunchpad`、`MyFinderAppDesktopBg` 等隐藏辅助窗口。
两个主窗口都没有可用的 UI Automation 子节点，是自绘窗口；窗口本身可见且处于置顶样式。

## 已恢复的关键函数

地址均为相对 `Dock_64.exe` 文件映像基址 `0x140000000` 的 RVA。

| RVA | 恢复出的职责 | 证据 |
| --- | --- | --- |
| `0x118a20` | MyDock 主窗口创建：注册 `MyDockAPP`、调用 `RegisterTouchWindow`、设置 `MyDockAPPptr` 窗口属性 | angr 伪代码；窗口类名、`SetPropW` 交叉确认 |
| `0x106130` | `MyDockAPP` 的 WndProc；分派鼠标移动、按下/抬起、右键与定时器分支 | 反编译的 `switch`/比较链 |
| `0x101f40` | 鼠标移动更新：检查悬浮/激活状态、更新指针相关状态并安排后续更新 | 反编译 `sub_140101f40` |
| `0xfd300` / `0xfd5e0` / `0xefd90` | 左键按下、左键抬起、右键菜单入口 | WndProc 的 0x201/0x202/0x204 分支 |
| `0x13b580` | `MyDockBar::Ico_Big_scale` 的线程池提交入口 | 引用 `Ico_Big_scale` bind/thread lambda，`BigBinderHelper` 调用交叉确认 |
| `0x13b870` | `MyDockBar::Ico_Small_scale` 的线程池提交入口 | 同上，引用 `Ico_Small_scale` lambda |
| `0x149bb0` / `0x149ea0` | `DrawBg_Theme` / `DrawBg_Com` 的线程池提交入口 | 引用对应的 D2D 背景 lambda |
| `0x23bf70` | MyFinder 主窗口创建：注册 `MyFinderApp`、设置 `MyFinderBarPtr` | 反编译伪代码与窗口类名字符串 |
| `0x229060` | `MyFinderApp` 的 WndProc | `CreateWindowExW` 参数中的 WndProc 地址 |
| `0x23d9c0` | MyFinder 绘制分发：创建 D2D 目标并调度 `DrawLeftMenu` 等状态项回调 | 反编译伪代码与 lambda vftable 引用 |

`Ico_Big_scale`、`Ico_Small_scale`、`DrawBg_Theme`、`DrawBg_Com` 的入口只是把回调
（40 字节左右的闭包）交给线程池，闭包内部再执行 D2D 绘制/缩放；部分闭包函数是
无 unwind 信息的叶函数，不在 `.pdata` 函数表里，因此没有逐个还原最终绘制指令。
这是本次反编译的边界，不应把这份记录说成完整源码级还原。

## 从配置读出的默认行为

安装目录 `config.ini`（以及 `%APPDATA%` 对应的 Steam 云存档副本）给出了可直接核对的参数：

```ini
[normal]
dockicoeffect=0     ; 0 无、1 放大、2 选择、3 光照、4 放大和光照、5 选择和光照
defaultsize=45
maxsize=128
iconspace=3
edgedistance=-5
blurvalue=30
showicontag=1
runicon=1
[dockfinder]
mydock=1
myfinder=1
[finder]
finderheight=24
audio=7
battery=0
display=0
wifi=0
bluetooth=6
systemtime=1
systemcontrol=2
search=0
systemIME=4
systemtray=5
finderbgtype=0
```

这里能确定的不是某个具体缓动函数，而是状态栏高度 24、默认图标 45、放大上限 128、
图标间距 3、底边 -5、悬浮标签开启，以及输入法、电池、Wi-Fi、蓝牙、时间、搜索、
控制中心、托盘等状态项各自有独立编号。Dock 的 `dockicoeffect` 是六档效果枚举，
不是单一的“开/关放大”。

## 对 LiquidWidget 的落地

这里只把观察到的行为与公开可见的布局参数移植为 LiquidWidget 自己的 C#/WPF 实现，
没有把原程序的二进制、图片皮肤或反编译代码整段复制进仓库。

| 项目 | LiquidWidget 的实现 |
| --- | --- |
| Dock 默认尺寸组 | 图标 45、放大倍率 `128/45`、范围 144、间距 3、底边 -5；旧版 38/1.55/141/9/8 的未修改配置自动迁移 |
| Dock 放大与标签 | 保留真实桌面玻璃胶囊与连续悬停放大；为最大 128px 图标预留顶部 40 DIP 标签区；运行指示点改为白色 4px 圆点 |
| 菜单栏左端 | MyFinder 式苹果轮廓自绘标志（不复制原程序图片），保留前台应用名与原生菜单镜像 |
| 菜单栏状态项 | 增加输入法/键盘布局状态（中/繁/EN/あ/한），点击切换当前语言；默认高度改为 24；保留电池、网络、搜索、控制中心、日期时间 |
| 设置窗口背景 | 与 WinIslands 设置窗口一致：24px 圆角、1px 窗沿、液态玻璃上叠 25% 主题色（`#401C1C1E` / `#40F2F2F7`）；抓屏关闭或失败时退回 `#1C1C1E` / `#F2F2F7` 不透明底板 |
| 回归测试 | `LIQUIDWIDGET_SETTINGS_DIR` 可指定隔离配置目录，避免 `--diagnose` 覆盖用户的 `settings.json` |

### 仍未做到源码级还原的部分

- D2D 闭包内部的精确放大曲线、主题九宫格贴图与阴影参数尚未逐条伪代码化；当前沿用项目已有的余弦钟形放大与液态玻璃材质。
- MyFinder 的系统托盘、蓝牙/音频控制中心、天气和 CPU/内存监视等完整弹层没有全部移植；当前保留了原生应用菜单、输入法、电池、网络、搜索、控制中心和日期时间。
- 原程序的 launchpad、窗口最小化到 Dock、文件夹扇形展开和自定义皮肤未移植。
