# 验收记录 · Liquid Widget 1.0.4

## 本版变更

- 默认视觉搭配改为 **晶莹通透**（新装用户首启即选中），`Blur` 由 0.15 调到 **0.10**，色散仍在清晰通道生效。
- 其余材质、自适应墨色、交互与性能逻辑未动；金色哈希不变。

## 环境

| 项 | 值 |
| --- | --- |
| 系统 | Windows 10.0.26100（Windows 11 24H2 内核） |
| CPU | AMD Ryzen 7 3700X（8C/16T） |
| 显示器 | 2560×1440，单屏，100% 缩放 |
| 构建 | .NET SDK 8.0.425，Release，win-x64 自包含单文件 |
| 玻璃材质 | LiquidGlass（随包源码，仅改 TFM 并增加亮度/刷新率导出） |

## 已实测

### 1. 渲染基准

```
> LiquidWidget.exe --selftest
golden hash : 09268A4DD95E087A65E4130C68B001BE6A427908A4B26D1144015B6F6B53B7FB
expected    : 09268A4DD95E087A65E4130C68B001BE6A427908A4B26D1144015B6F6B53B7FB
SELFTEST OK
```

Debug 与 Release、修改前后各跑一次，哈希一致（只改了宿主侧属性，合成器未动）。

首次启动写入的设置里 `Style=3`；外观页滑杆回读为「模糊 0.10 / 折射 34 / 边沿 26 / 高光 0.95」，与预设一致。

### 2. 界面结构（`--diagnose`）

- 5 个可见窗口：时钟 340×152、系统监控 340×226、天气 340×214、便签 340×256、控制中心 520×612。
- 视觉树逐元素检查：无文字被裁切（`CLIPPED`）、无元素越出窗口（`outside`）、无 0 尺寸可见控件。
- 天气详情、便签计数等曾因列宽不足被裁，已改为整行布局并通过复查。
- 控制中心三页都能正确切换（自检 `--page 0/1/2`），控件均为玻璃膜绘制。

### 3. 抓屏排除与回退

在同一屏幕坐标（时钟卡片中心）采样：

| 状态 | 像素 |
| --- | --- |
| 开启「排除出屏幕捕获」（真实折射） | `54,26,26`（背后的桌面画面） |
| 关闭（不透明回退） | `18,20,27`（回退底色 #12151C） |
| 重新开启 | 桌面画面再次出现 |

说明窗口确实从捕获里挖掉，且关闭玻璃后是有底的不透明外观，没有半透明残影。

### 4. 交互与持久化（UI Automation）

- 单实例：第二次启动 → 已有进程把控制中心叫到前台，第二个进程退出。
- 组件开关：关闭「天气」→ 窗口消失、`settings.json` 中 `weather.Enabled=false`；重新打开即恢复。
- 全部显示 / 全部隐藏：4 张卡片随之显示/隐藏。
- 关闭按钮只是隐藏窗口；再次启动 exe 可重新打开。
- 键盘：分段栏聚焦后 `←/→` 切页；`Esc` 隐藏控制中心（输入框内不触发）。
- 读屏：按钮为 Button、开关为 Button+TogglePattern、分段栏为 Tab（名称「页面切换」）、滑杆为 RangeValue。
- 设置改动 700ms 防抖写盘；退出时先提交便签再写设置，不丢输入。

### 5. 性能

| 场景 | 单核占用 |
| --- | --- |
| 4 卡片常驻（动态壁纸） | 9.5% |
| 4 卡片 + 控制中心 | 23.4% |
| 仅托盘 | ≈ 0% |

- 单帧合成：卡片 2–3ms，控制中心 10–11ms；`BitBlt` 抓屏约 25ms/帧（520×612）。
- 静止刷新：卡片 10fps、控制中心 1.25fps（失焦 0.25fps）；拖动/激活后 700ms 内 60fps 快速模式。

## 需要人眼确认的项

自动化只能证明「画出来了、没裁切、像素合理」，以下建议在实际桌面过一遍：

1. 纯黑、深灰、浅色、复杂照片四种壁纸下，卡片文字与图标是否始终可读（墨色应在 1 秒内自动切换）。
2. 125% / 150% 缩放与双屏混合 DPI 下，圆角与边沿宽度是否连续。
3. 拖动卡片时玻璃是否只滞后约 0.1 秒，无撕裂。
4. 在动态壁纸/视频上长时间开着四张卡片的发热与风扇表现（本机为动态壁纸，已测 9.5%）。
5. 远程桌面/锁屏恢复后玻璃是否恢复；若未恢复，重新打开控制中心或切换一次「排除出屏幕捕获」即可重新激活。

## 未验证 / 明确不做

- 多显示器自动排版（只按主屏工作区给默认位置，坐标可跨屏保存）。
- 触摸与手写笔。
- 高对比度主题下的替代配色（当前仍用玻璃+墨色方案）。
- 托盘原生菜单无法玻璃化，这是 NotifyIcon 的系统行为。

## 1.0.0 正式版发布资产

| 资产 | 验证 |
| --- | --- |
| `LiquidWidget-1.0.0-windows-x64-portable.exe` | `--selftest` 通过，哈希一致 |
| `LiquidWidget-1.0.0-windows-arm64-portable.exe` | PE Machine = 0xAA64（ARM64），本机无法运行验证 |
| `LiquidWidget-1.0.0-windows-x64-installer.msi` | 静默安装 → 开始菜单快捷方式 → `--selftest` → 静默卸载，目录与快捷方式均清理干净 |
| `SHA256SUMS.txt` | 三个资产的 SHA-256 |

安装包为当前用户范围（`%LocalAppData%\Programs\Liquid Widget`），不需要管理员权限，卸载后不留文件与快捷方式。

## 1.0.1beta1 新增功能验证

| 项 | 结果 |
| --- | --- |
| 七张卡片同时显示 | 5 张在右列（时钟→日历），番茄钟/快捷启动自动排到左列；无越界 |
| 新卡片结构自检 | `--diagnose`：0 处文字裁切、0 处元素越界 |
| 番茄钟 | UIA 点「开始」→ 按钮变「暂停」→ 点「暂停」→ 变「继续」；倒计时与圆环同步 |
| 日历 | 点「下一月」→ 标题从 `2026 年 12 月` 变为 `2027 年 1 月`；今天高亮正常 |
| 快捷启动 | 6 个格子分别暴露为 Button（notepad / explorer / 添加程序），图标取自程序 |
| 控制中心开关 | 关闭「日历」→ 卡片数 7→6，开启 → 6→7，设置写入磁盘 |
| 全局快捷键 | `Ctrl+Alt+L` 在本机已被占用（Win32 1409），自动回退到 `Ctrl+Alt+Shift+L`；按下后 7 张卡片全部隐藏，再按全部恢复 |
| 快捷键文案 | 「通用」页显示实际注册的组合，不是写死的首选组合 |

未验证：番茄钟 25 分钟完整走完的托盘提示（与暂停/继续共用同一计时状态机，未做 25 分钟实跑）；快捷启动点击真实启动程序（只验证了图标与按钮，未在本机弹出外部程序）。

## 1.0.1 正式版发布资产验证

| 资产 | 验证 |
| --- | --- |
| `LiquidWidget-1.0.1-windows-x64-portable.exe` | `--selftest` 通过，哈希 `09268A4D…53B7FB`；ProductVersion 1.0.1 |
| `LiquidWidget-1.0.1-windows-arm64-portable.exe` | PE Machine = 0xAA64（ARM64），本机为 x64 无法运行 |
| `LiquidWidget-1.0.1-windows-x64-installer.msi` | 静默安装 → 开始菜单快捷方式 → 安装目录 `--selftest` → 静默卸载，文件与快捷方式均清理干净 |
| `SHA256SUMS.txt` | 三个资产的 SHA-256，与本地清单逐行一致 |

发布流程：源码提交 → `v1.0.1` tag → 四个资产上传 GitHub Release；本地只保留 x64 便携版。

上传后核对：GitHub API 返回的三个资产字节数与本地文件完全相同，`SHA256SUMS.txt` 内容逐行一致；从 Release 回下载大文件时本机网络卡在 0 字节，未做「下载后重算哈希」这一步，已用字节数 + 清单一致性替代。

## 1.0.2beta1 新增功能验证（第一批）

| 项 | 结果 |
| --- | --- |
| 目标框架升级 | `net8.0-windows10.0.19041.0` 还原与构建通过，x64/arm64 均可发布 |
| 媒体卡片 | 检测到本机 Bilibili 会话，显示标题《吉量…》与 0:02 进度；空会话显示“未在播放” |
| 音量卡片 | CoreAudio 初始化成功（显示“系统主音量”），滑块与系统音量同步 |
| 天气增强 | 成功取到 AQI/降水/UV 并分两行显示（北京） |
| 待办卡片 | UIA 输入“买牛奶”点添加，列表出现该条目 |
| 剪贴板卡片 | 复制探针文本后 2 秒内出现在列表，点击回写 |
| 更新检查 | 请求 GitHub Release 成功，提示“已是最新版本（1.0.1）” |
| 11 张卡片与 3 列布局 | 全部显示，无文字裁切，无错误日志 |
| 全屏自动隐藏 / 夜间高光 / 配置导入导出 | 已接入界面与设置；全屏与导入导出未做侵入式实跑（导入会重启程序） |

未完成（下一批）：卡片缩放/网格吸附、农历与日程、系统监控的电池/Top 进程/GPU、中英文切换。

## 1.0.2 正式版发布资产验证

| 资产 | 验证 |
| --- | --- |
| `LiquidWidget-1.0.2-windows-x64-portable.exe` | `--selftest` 通过，哈希 `09268A4D…53B7FB`；ProductVersion 1.0.2 |
| `LiquidWidget-1.0.2-windows-arm64-portable.exe` | PE Machine = 0xAA64（ARM64），本机仅能校验格式 |
| `LiquidWidget-1.0.2-windows-x64-installer.msi` | 静默安装 → 开始菜单快捷方式 → 安装目录 `--selftest` → 静默卸载，无残留 |
| `SHA256SUMS.txt` | 三个资产的 SHA-256，与本地清单一致 |

发布流程：源码提交 → `v1.0.2` tag → 四个资产上传 GitHub Release；本地只保留 x64 便携版。

## 1.0.3beta1 迭代验证

环境同 1.0.2（Ryzen 7 3700X / AMD Radeon Pro WX 3200 / 2560×1440 / Windows 10.0.26100）。
本版为 beta，按仓库规则只在本地留最小产物，不上传远端。

### 1. 渲染基准与哈希

```
> LiquidWidget.exe --selftest
golden hash : 09268A4DD95E087A65E4130C68B001BE6A427908A4B26D1144015B6F6B53B7FB
expected    : 09268A4DD95E087A65E4130C68B001BE6A427908A4B26D1144015B6F6B53B7FB
SELFTEST OK
```

合成器公式未改；只新增了 `BackdropColor` 采样（与 `BackdropLuminance` 同一轮、同一片中心区域）。

### 2. 渲染后端

| 启动方式 | 自检输出 |
| --- | --- |
| 默认（硬件加速开） | `AMD Radeon Pro WX 3200 Series · Tier 2（完整硬件加速）· 硬件加速=开` |
| `--safe-render` | `AMD Radeon Pro WX 3200 Series · Tier 2（完整硬件加速）· 已关闭硬件加速 · 硬件加速=关` |

`--perf` 对照（只有控制中心一块玻璃，6 秒采样）：

| 模式 | 帧数 | 单帧合成 | 进程 CPU |
| --- | --- | --- | --- |
| 硬件 | 7 帧 / 6s | 11.9ms | 57% 单核 |
| 软件 | 2 帧 / 6s | 11.8ms | 36% 单核 |

软件模式抓屏频率按设计减半（idle 从 800ms 提到 1600ms，失焦 8000ms），所以帧数更少但单帧成本不变。
硬件加速的收益体现在 WPF 合成与上屏，不改变 CPU 合成耗时——这一点已在 README 的已知限制里写明，
避免把「硬件加速」说成 GPU 计算折射。

### 3. 全部卡片与卡片设置窗口

| 检查 | 结果 |
| --- | --- |
| `--diagnose --cards` | 19 个窗口（18 张卡片 + 控制中心）全部渲染，`CLIPPED` = 0 |
| 卡片尺寸 | 时钟 340×152、系统 340×320、天气 340×252、便签 340×268、日历 340×316、番茄钟 340×208、启动器 340×268、媒体 340×276、音量 340×328、待办 340×316、剪贴板 340×292、世界时钟 340×208、电池 340×158、热榜 340×292、汇率 340×226、网络 340×196、计时器 340×272、专注 340×226 |
| `--diagnose --only <卡片名>` ×18 | 每张卡片 + 它的设置窗口都能打开、渲染、退出码 0，`CLIPPED` = 0 |
| 卡片设置窗口 | 442×560 整块玻璃；尺寸分段栏、贴边开关、卡片专属行、重置/隐藏按钮均在位 |

第一轮 `--cards` 曾出现自检超时：同时开 24 块玻璃时，`DispatcherTimer` 默认 Background 优先级
被渲染队列饿死，导致 dump 定时器不触发。已把自检定时器提到 `DispatcherPriority.Normal`，
复测 19 个窗口 90 秒内完成。这是自检工具的问题，不是卡片运行时的问题（逐张检查一直通过）。

### 4. 设置结构迁移

- 控制中心五页（小组件/布局/外观/通用/维护）均无单卡专属选项；天气城市、番茄钟时长、剪贴板策略、
  日历 ICS、系统显示项、音量应用列表都只在卡片右键「设置…」里。
- 卡片右键菜单：设置 / 折叠 / 隐藏 / 重置位置 / 打开控制中心；隐藏会同步控制中心开关（`HideRequested`）。
- 单卡设置写入后立即生效（尺寸、贴边、专属项），并沿用 700ms 防抖落盘。

### 5. 未验证 / 明确未做

- GPU 计算着色器版的折射（HLSL/D3D11 compute）本版未实现，硬件加速只覆盖 WPF 渲染管线与上屏。
- 按应用音量的真实多应用场景（本机没有稳定发声的会话，只验证了枚举失败时的降级文案）。
- 自动更新的「下载 → 换包 → 重启」完整链路（只验证了资产选择与下载函数编译；未对正式 Release 资产实跑，避免替换当前运行的程序）。
- 布局方案切换后的实际摆位、点击穿透后的鼠标行为：逻辑已接入，未做侵入式实跑。
- 多显示器混合 DPI 下的吸附与贴边：只有单屏环境，代码按每屏工作区计算。

### 6. 右键菜单玻璃化

系统 ContextMenu / ContextMenuStrip 换成了自绘窗口 `GlassMenuWindow`（`GlassChrome` + `LiquidGlassLayer`，
圆角 14，行高 34、行圆角 9），因此菜单背后是真实的抓屏折射，而不是给菜单加一层半透明底色。

| 入口 | 验证方式 | 结果 |
| --- | --- | --- |
| 卡片右键 | `--diagnose --cards` 后菜单模型组装；`--menu` 实际弹窗 | 220×93，`LiquidGlassLayer` 在位，0 裁切 |
| 子菜单 | `--menu` 自动展开第二级 | 220×50，贴在父菜单右侧（x=父右边−6），0 裁切 |
| 系统托盘右键 | `--diagnose --tray` 直接弹托盘菜单 | 220×204，7 项 + 2 条分隔线，0 裁切 |
| 输入框右键 | 全局 `ContextMenuOpening` 类处理器接管 `TextBox` | 撤销/重做/剪切/复制/粘贴/删除/全选，按状态禁用 |

同时确认了两件事：

- 菜单窗口也走 `WDA_EXCLUDEFROMCAPTURE`，所以截图/录屏里看不到菜单（与卡片一致，README 已写明）。
- 菜单是复用实例（主/子各一个），不是每次新建窗口，避免 `LiquidGlassLayer` 句柄累积。

### 7. 菜单首帧与玻璃层级修正

| 问题 | 处理 | 验证 |
| --- | --- | --- |
| 菜单先全透明再出现玻璃 | 以 `Opacity=0` 上屏，轮询第一帧（`FrameCount`）合成完成后再置 1；220ms 超时兜底 | `--menu` 反复弹窗，窗口均为 220×93 / 220×50，无空窗 |
| 两层玻璃重叠时透出桌面洞 | 抓屏后用 `BackdropPatcher` 把位于本窗口下方的其它玻璃窗口重新渲染并贴回背景（Pbgra32 叠加，120ms 快照缓存，z 序来自 `GetWindow(GW_HWNDNEXT)`） | `--overlap` 把控制中心压到时钟卡片上，`backdrop patches: 6`（约 2 秒内） |
| 命令面板按需求移除 | 删除 `CommandPaletteWindow`、`Ctrl+Alt+Space` 注册、设置项与托盘菜单项 | 全仓库无 `CommandPalette`/`命令面板` 引用 |

层级补丁只处理"我们自己家的玻璃窗口"：普通程序窗口压住卡片时，卡片本来就被盖住，
不会参与取样；如果后续仍看到异常，需要拿到具体窗口与是否置顶的现场再定位。

顺带修掉了一个尺寸迁移问题：枚举顺序调整后，旧设置里的 `Size=1` 会被读成「小」，
卡片从 340 变成 292。已把枚举顺序恢复为 `Small=0 / Normal=1 / Large=2`，复测时钟卡片回到 340×152。

## 1.0.3 正式版发布资产验证

| 资产 | 大小 | 验证 |
| --- | --- | --- |
| `LiquidWidget-1.0.3-windows-x64-portable.exe` | 72,995,188 B | `--selftest` 通过，哈希 `09268A4D…53B7FB`；ProductVersion 1.0.3；PE Machine 0x8664 |
| `LiquidWidget-1.0.3-windows-arm64-portable.exe` | 69,197,772 B | PE Machine 0xAA64（ARM64）；本机为 x64，仅校验格式与嵌入版本 |
| `LiquidWidget-1.0.3-windows-x64-installer.msi` | 66,228,224 B | 静默安装 → `%LocalAppData%\Programs\Liquid Widget\Liquid Widget.exe`（ProductVersion 1.0.3，`--selftest` 通过）、开始菜单快捷方式存在；静默卸载后安装目录与快捷方式均被清除，无残留进程 |
| `SHA256SUMS.txt` | — | 三个资产的 SHA-256，与本地文件逐行一致 |

SHA-256：

```
80e6bbeba09449984e2a1ba7c7ae3320a1e895b0174bc52de4d87d21d6193e9a  LiquidWidget-1.0.3-windows-arm64-portable.exe
4b1bda9cde6ed10ec11569f2a9d03b4ca55033caf87d3e3e3ea20e24a13407ea  LiquidWidget-1.0.3-windows-x64-installer.msi
303a5eeac7d461fc85a082efc225e1e97b6d6aae36f5508a55f63ac6c94c64d6  LiquidWidget-1.0.3-windows-x64-portable.exe
```

本地按仓库规则只保留 `releases/1.0.3/LiquidWidget-1.0.3-windows-x64-portable/` 下的 x64 便携版；
beta 目录在正式版发布后删除，不保留重复副本。

上传后核对（`gh release view v1.0.3`）：4 个资产均为 `uploaded`，字节数与本地逐一相同
（x64 72,995,188 / arm64 69,197,772 / MSI 66,228,224 / SHA256SUMS 336）；Release 非 draft、非 prerelease，
已标记为 Latest，tag `v1.0.3` 指向提交 `69e9803`。Release 正文取自本文件同版更新记录。

## 1.0.4beta1 迭代验证

本版为 beta，按仓库规则只在本地保留最小产物，不上传远端。

| 检查 | 结果 |
| --- | --- |
| Release 构建 | 0 错误、0 警告（.NET SDK 8.0.425） |
| `--selftest` | 金色哈希 `09268A4D…53B7FB`，SELFTEST OK |
| `--diagnose --cards` | 25 张卡片 + 控制中心全部渲染，`CLIPPED` = 0 |
| `--diagnose --only` × 7 新卡片 | 倒数日 / 习惯打卡 / 下载进度 / 截图 / 会议 / 快捷开关 / 通知未读：退出码 0、`CLIPPED` = 0 |
| 控制中心 `--page 0…4` | 五页全部渲染，`CLIPPED` = 0 |
| 错误日志 | 只有本机常见的全局快捷键被占用（候选组合均被占用），无新增异常 |
| 补做后复测 | 便签 / 待办 / 系统监控 / 媒体 / 时钟 逐张 `--only`：退出码 0、0 裁切；`--selftest` 仍 OK |

### 本版逻辑已接入、未做侵入式实跑

- 遮挡停抓屏（`WindowFromPoint` 9 点采样 + 虚拟桌面 COM）与恢复
- 自动布局规则（前台程序 / 时间段 / 电源）切换与还原
- 网格吸附、对齐参考线、拖动改高度、仅此屏过滤
- 抓屏失败退避重试、诊断包生成、性能面板数据
- 官方预设与噪点/暗角/渐变/强调色、入场与折叠动画
- 便签搜索/Markdown/固定/导出、待办提醒与排序、日历事件点/多源/提醒、天气分钟降水与 IP 定位、
  媒体跳转与循环、音量记忆、番茄钟任务/白噪音/周报、启动器分页、剪贴板文件与预览、汇率提醒、世界时钟共同工作时间
- 系统 GPU（PDH 计数器）、Wi-Fi/蓝牙无线电、通知监听（需系统授权）
- 卡片分组标签切换、贴边全高侧栏、热区温度（PDH）、歌词窗口（lyrics.ovh）
- 待办子任务小窗（待办行右键 →「子任务…」）与网盘同步文件（手动导出 / 导入合并）
- 音量输出设备：枚举播放设备（`IMMDeviceCollection` + 注册表好友名）与 `IPolicyConfig.SetDefaultEndpoint` 循环切换

## 1.0.4 正式版发布资产验证

| 资产 | 大小 | 验证 |
| --- | --- | --- |
| `LiquidWidget-1.0.4-windows-x64-portable.exe` | 73,059,194 B | `--selftest` 通过（`09268A4D…53B7FB`），ProductVersion 1.0.4，PE Machine 0x8664 |
| `LiquidWidget-1.0.4-windows-arm64-portable.exe` | 69,261,795 B | PE Machine 0xAA64（ARM64）；本机 x64 只校验格式与嵌入版本 |
| `LiquidWidget-1.0.4-windows-x64-installer.msi` | 66,293,760 B | 静默安装 → `%LocalAppData%\Programs\Liquid Widget\Liquid Widget.exe`（ProductVersion 1.0.4，`--selftest` 通过）、开始菜单快捷方式存在；静默卸载后目录与快捷方式均清除，无残留进程 |
| `SHA256SUMS.txt` | 336 B | 三个资产的 SHA-256，与本地文件逐行一致 |

SHA-256：

```
65dc811184adc7ab5938e351472df0b2583695cee3b6955cf6dd13b72f9af3eb  LiquidWidget-1.0.4-windows-arm64-portable.exe
aeda49e9adebadf4de7e7685639f86c9ae0f2a7c098046274ef53a063d63d092  LiquidWidget-1.0.4-windows-x64-installer.msi
608af271c39563ec734478915b4cd3b7308a6dd19701700168d1f7ee607e0724  LiquidWidget-1.0.4-windows-x64-portable.exe
```

本地按仓库规则只保留 `releases/1.0.4/LiquidWidget-1.0.4-windows-x64-portable/` 下的 x64 便携版；
beta 目录在正式版发布后删除。

上传后核对（`gh release view v1.0.4`）：4 个资产均为 `uploaded`，字节数与本地逐一相同
（x64 73,059,194 / arm64 69,261,795 / MSI 66,293,760 / SHA256SUMS 336）；Release 非 draft、非 prerelease，
已标记为 Latest，tag `v1.0.4` 指向提交 `a7054be`。

### 本版明确未做

- GPU 计算着色器（HLSL/D3D11 compute）版折射
- 磁盘 SMART、网络按进程归因


## 1.0.5beta1 迭代验证（Dock / 顶部菜单栏迁移）

- 从 WinIslands 迁移 Dock 与顶部菜单栏；两者默认关闭，控制中心新增「Dock」「菜单栏」两个页签（共 7 页）
- Debug 构建 0 错误；运行冒烟：启用 Dock 时窗口创建成功，工作区底部预留 61px（Dock 胶囊实际高度）；启用菜单栏后顶部预留 28px；关闭后均恢复
- Release win-x64 单文件自包含发布成功：LiquidWidget-1.0.5-beta1-windows-x64-portable.exe，73,159,952 B（设置内容改版后重新发布），ProductVersion 1.0.5-beta1，FileVersion 1.0.5.0
- --selftest 通过：golden hash 09268A4DD95E087A65E4130C68B001BE6A427908A4B26D1144015B6F6B53B7FB
- SHA-256：A6C22FD618B60D071035B521B7DD698772EE875DCC6951A98038E3EEA3279A94（本地 SHA256SUMS.txt 已写入）
- 发布时用户仍有一个 1.0.5-beta1 实例在跑（锁住 exe），按「不杀用户程序」原则把旧 exe 改名为 `…portable.old.exe` 后再写入新包；退出该实例并重启后即可用新界面，旧文件可删

### 1.0.5beta1 设置界面改版（WinIsland 式）

- 窗口 800×730：标题栏 50px；主体左侧 204px 玻璃导航（7 项，选中项强调色圆角条）+ 右侧内容区；页标题 20.5px、副标题 11px、搜索框 230×34；页脚右侧「导出配置 / 导入配置」
- 设置搜索：内置 33 条索引（标题 / 关键字），匹配后列出前 8 条并跳到对应页
- `--diagnose` 视觉树：`WINDOW ControlCenterWindow … size=800x730`；7 个 `设置页 …` 导航项；页标题 `fs=20.5`；搜索框 `name='搜索设置'`
- `--page 0…6` 逐页渲染：退出码 0、`CLIPPED` = 0；内容宽度 526、页面 ScrollViewer 528×529，无横向溢出
- `--slot <名字>`：自检用独立单实例名，可与正在运行的主实例并行；本次用它避开用户已启动的 1.0.5-beta1 实例
- 同步把 `Program.VersionText` 从 1.0.4 修正为 1.0.5beta1（与 csproj / CHANGELOG 一致）

### 1.0.5beta1 设置内容改版（WinIsland 表单控件）

- 新增 `Shell/WinUi.cs`：照搬 WinIsland `SettingsWindow.xaml` 的控件样式（CheckBox 18×18 / 圆角 6 / 1.2 边框 / 强调色勾、Slider 4px 轨道 + 14px 拇指、TextBox 圆角 9、Button 圆角 10、ComboBox + 圆角弹出列表），颜色走 `InkPalette` 新增的 Field / FieldBorder / Hover / Card / OnAccent 与 `WinUi.Install` 的画刷键
- `SettingsUi` 改成 WinIsland 行：Toggle → 复选框 + 缩进说明；Slider/Number → 12px 半粗标签 + 右对齐数值 + 300px 滑杆；Text/Multiline → 圆角输入框 +「保存」按钮；Choice → 下拉框；Buttons → 圆角按钮组
- 控制中心各页直接用的 GlassButton / GlassToggle / GlassSegmented / GlassCardButton / GlassSurface 行全部换成 WinUi 控件（小组件复选列表、布局方案与规则表单、外观搭配与染色下拉框、官方预设 / 我的预设、维护页按钮、页脚导出导入、标题栏关闭）
- 每张卡片自己的设置窗口：尺寸 `GlassSegmented` → `WinUi.Combo`；重置位置 / 隐藏 / 恢复默认高度 / 关闭 → `WinUi.Button`；专属项通过 SettingsUi 自动获得同一套样式
- 修复：把 InkPalette 画刷直接塞进 ResourceDictionary 会被 WPF 冻结，导致墨色切换报只读异常；改为放克隆副本并在 `Ink.Changed` 时整体换新
- 验证：`--diagnose --slot`（UiDump 深度 14 → 26，否则看不到控件）逐页：布局页 3 复选框 / 1 下拉；外观页 5 复选框 / 10 滑杆 / 2 下拉；全部 `CLIPPED` = 0。UI Automation 枚举设置窗口：25 个 CheckBox（全部卡片名）、搜索 Edit、按钮；窗口 800×730
