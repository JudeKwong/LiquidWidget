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

## 1.0.5beta2 · MyDockFinder 对照与 WinIslands 设置背景

### 反编译证据

- 对象：Steam 版 MyDockFinder `Dock_64.exe` 1.19.1.0，SHA-256 `F7CC483E…E734FF`；另存隔离副本到 `%TEMP%\mdf-analysis`
- 隔离副本启动后枚举到 `MyDockAPP`（2560×269）与 `MyFinderApp`（2560×24，窗口高 24）等类窗口
- 使用 angr 10.0.10 + Capstone 反编译并交叉核对 MyDock 创建函数 `0x118a20`、WndProc `0x106130`、鼠标分派 `0x101f40/0xfd300/0xfd5e0/0xefd90`、Ico_Big_scale/Ico_Small_scale/DrawBg_Theme/DrawBg_Com 线程入口、MyFinder 创建函数 `0x23bf70` 与 WndProc `0x229060`
- 直接恢复的配置默认值：图标 45、最大 128、间距 3、底边距 -5、菜单栏高度 24；方法级证据与未还原边界写入 [MYDOCKFINDER-REVERSE-ENGINEERING.md](MYDOCKFINDER-REVERSE-ENGINEERING.md)

### 构建与纯逻辑探针

| 检查 | 结果 |
| --- | --- |
| Release 构建 | 0 错误；仅保留既有的 2 个 `QuickSwitchService` 未使用字段警告 |
| `--selftest` | `09268A4D…53B7FB`，SELFTEST OK（渲染公式未改） |
| 默认尺寸组 | 45 / 128/45 / 144 / 3 / -5 / 菜单栏 24 全部通过 |
| 旧设置迁移 | 只有尺寸组五项均为旧默认值才迁移；自定义值（图标 60、倍率 1.55 等）保持不变；旧菜单栏 28 → 24 |
| 放大曲线 | 指针中心 = 128/45，边缘 = 1，中点介于两者；18 个图标的基准槽位与放大后中心顺序都不重叠 |
| 窗口高度 | 45/最大倍率/-5 时为 191 DIP（另加 4 DIP 窗口余量），给 128px 放大图标上方留出气泡标签区 |

### 隔离 UI 自检

设置 `LIQUIDWIDGET_SETTINGS_DIR` 指向临时目录（不改用户 `settings.json`），运行：

```powershell
LiquidWidget.exe --diagnose out\dockmenu --slot docktest
LiquidWidget.exe --diagnose out\dockmenu-page5 --slot dockpage5 --page 5
LiquidWidget.exe --diagnose out\dockmenu-page6 --slot dockpage6 --page 6
```

| 项 | 结果 |
| --- | --- |
| 可见窗口 | DockWindow 2560×195 @ (0,1192)；MenuBarWindow 2560×24 @ (0,0)；ControlCenterWindow 800×730 |
| `CLIPPED` | Dock 页、菜单栏页与总览均为 0 |
| Dock 图标 | 18 个槽位：45×45，间距 3+，运行中图标下 4px 白色圆点；第 8 个图标可见 45×45 基准态 |
| Dock 负边距 | UI dump 中 DockBackdrop 底部有 5px 标为 `outside`，这是 `edgedistance=-5` 的有意裁切，不是布局溢出；工作区预留仍按胶囊高度 68 DIP |
| 菜单栏 | 24px 高；左侧 Viewbox 14×16 自绘标志 + 「访达」+ 原生 文件/编辑/查看/窗口/帮助；右侧出现「中」输入法项、后台应用、电池/网络折叠、搜索、控制中心、日期、时间，均未裁切 |
| 设置窗口背景 | 渲染图四角为透明圆角（24px），内部为不透明合成；玻璃启用时是抓屏 + 25% `#1C1C1E` 色罩，关闭/失败代码路径为 `#1C1C1E` 不透明底板；与 WinIslands `WindowBgBrush` 配色一致 |

未在本轮实机验证：鼠标真实悬停时 128px 放大的完整逐帧手感、输入法按钮在只有一种输入语言时的实际切换结果、以及玻璃关闭/失败时切换背景的肉眼截图（由代码路径和渲染像素间接确认）。

### 1.0.5beta1 设置内容改版（WinIsland 表单控件）

- 新增 `Shell/WinUi.cs`：照搬 WinIsland `SettingsWindow.xaml` 的控件样式（CheckBox 18×18 / 圆角 6 / 1.2 边框 / 强调色勾、Slider 4px 轨道 + 14px 拇指、TextBox 圆角 9、Button 圆角 10、ComboBox + 圆角弹出列表），颜色走 `InkPalette` 新增的 Field / FieldBorder / Hover / Card / OnAccent 与 `WinUi.Install` 的画刷键
- `SettingsUi` 改成 WinIsland 行：Toggle → 复选框 + 缩进说明；Slider/Number → 12px 半粗标签 + 右对齐数值 + 300px 滑杆；Text/Multiline → 圆角输入框 +「保存」按钮；Choice → 下拉框；Buttons → 圆角按钮组
- 控制中心各页直接用的 GlassButton / GlassToggle / GlassSegmented / GlassCardButton / GlassSurface 行全部换成 WinUi 控件（小组件复选列表、布局方案与规则表单、外观搭配与染色下拉框、官方预设 / 我的预设、维护页按钮、页脚导出导入、标题栏关闭）
- 每张卡片自己的设置窗口：尺寸 `GlassSegmented` → `WinUi.Combo`；重置位置 / 隐藏 / 恢复默认高度 / 关闭 → `WinUi.Button`；专属项通过 SettingsUi 自动获得同一套样式
- 修复：把 InkPalette 画刷直接塞进 ResourceDictionary 会被 WPF 冻结，导致墨色切换报只读异常；改为放克隆副本并在 `Ink.Changed` 时整体换新
- 验证：`--diagnose --slot`（UiDump 深度 14 → 26，否则看不到控件）逐页：布局页 3 复选框 / 1 下拉；外观页 5 复选框 / 10 滑杆 / 2 下拉；全部 `CLIPPED` = 0。UI Automation 枚举设置窗口：25 个 CheckBox（全部卡片名）、搜索 Edit、按钮；窗口 800×730

## 1.0.5beta2 打包与本地发布核对

- 版本号按迭代规则从 1.0.5beta1 递增为 **1.0.5beta2**：`Program.VersionText=1.0.5beta2`；csproj 的 NuGet `Version=1.0.5-beta2`（SemVer 要求），`InformationalVersion=1.0.5beta2`、`AssemblyVersion/FileVersion=1.0.5.2`
- `dotnet build LiquidWidget.sln -c Release`：0 错误，2 条既有 `QuickSwitchService` 未使用字段警告
- `dotnet publish src\LiquidWidget\LiquidWidget.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o build\publish-1.0.5beta2-x64`：成功（同一 2 条警告）；暂存目录复制完成后已删除
- 本地最小产物：`releases\1.0.5beta2\LiquidWidget-1.0.5beta2-windows-x64-portable\LiquidWidget-1.0.5beta2-windows-x64-portable.exe`
- 产物大小：**73,162,524 B**；ProductVersion=`1.0.5beta2`，FileVersion=`1.0.5.2`；SHA-256=`8541232DCCCCDE4139730C90D34EFBBBA0CC2C37FE2C4BDE2A65C4E4919D6B1C`
- 最终单文件 `--selftest`：`09268A4D…53B7FB`，SELFTEST OK
- 最终单文件隔离 `--diagnose`（`--slot releasebeta2`，配置目录走 `LIQUIDWIDGET_SETTINGS_DIR` 临时目录）：退出码 0，3 个可见窗口（Dock 2560×195、MenuBar 2560×24、ControlCenter 800×730），`CLIPPED=0`；临时自检目录已删除
- 文件管理核对：`releases\1.0.5beta2\` 下只有上述 1 个 exe，无旧 exe、安装包、压缩包、日志、配置、校验文件或临时文件；beta 版不上传远端
- 用户正在运行的 `1.0.5beta1` 实例（从 `releases\1.0.5beta1` 启动）未结束、未覆盖、未删除任何文件；其目录保持原样

## 1.0.5beta3 品牌统一与本地发布核对

- Dock / 顶部菜单栏对外文案全部改为 LiquidWidget：窗口标题 `LiquidWidget Dock` / `LiquidWidget Menu Bar`、应用库标题 `应用库 · LiquidWidget`、应用菜单「关于 LiquidWidget」「退出 LiquidWidget」、确认框标题、GitHub/文档链接指向 `JudeKwong/LiquidWidget`、默认前台应用文字 `LiquidWidget`
- `src/LiquidWidget/DockSystem` 下已无 `WinIslands` / `WinIsland` 字符串；命名空间迁移为 `LiquidWidget.DockSystem.Services` / `LiquidWidget.DockSystem.UI`，`App.cs`、`Core/AppSettings.cs`、`Shell/ControlCenterWindow.cs` 的引用同步更新；许可证和第三方声明中的原署名保留
- 版本按迭代规则递增为 **1.0.5beta3**：`Program.VersionText=1.0.5beta3`，csproj NuGet `Version=1.0.5-beta3`、`InformationalVersion=1.0.5beta3`、`AssemblyVersion/FileVersion=1.0.5.3`
- Release 构建与 `dotnet publish ... -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true`：0 错误，仅保留 2 条既有 `QuickSwitchService` 未使用字段警告
- 本地最小产物：`releases\1.0.5beta3\LiquidWidget-1.0.5beta3-windows-x64-portable\LiquidWidget-1.0.5beta3-windows-x64-portable.exe`；**73,163,130 B**；ProductVersion=`1.0.5beta3`，FileVersion=`1.0.5.3`；SHA-256=`C14B59191E1FBE93A636EC69BD2A3F61E2BD510DE5832045C95E316779671F3D`
- 最终单文件 `--selftest`：`09268A4D…53B7FB`，SELFTEST OK
- 最终单文件隔离 `--diagnose --slot releasebeta3`：退出码 0，3 个可见窗口，`CLIPPED=0`，UI 树中旧品牌计数 0；窗口标题为 `LiquidWidget Dock` / `LiquidWidget Menu Bar`；临时自检目录已删除
- 文件管理核对：`releases\1.0.5beta3\` 下仅 1 个便携版 exe，无旧 exe、安装包、压缩包、日志、配置、校验文件或临时文件；本次发布暂存目录已删除，beta 版不上传远端，旧的 `1.0.5beta2` 目录与正在运行的 `1.0.5beta1` 实例/目录均未被改动

## 1.0.5beta4 深色 / 浅色主题与本地发布核对

- `AppSettings.Theme` 新增应用级主题：`Dark`（默认）/ `Light`；旧配置没有该字段时按 `Dark` 处理，`EnsureDefaults` 会归一化为 `Dark` / `Light`
- 「外观 → 主题模式」下拉框提供「深色（默认）」「浅色」，并加入设置搜索索引；选择后立即写入隔离/用户 `settings.json`（`ChooseTheme` → `_store.SaveNow()` → `_manager.ApplyAppearance()`）
- `GlassChrome` 改为按 `AppSettings.IsLightTheme` 固定主题：浅色使用深墨色 + `#F2F2F7` 回退底板，深色使用浅墨色 + `#1C1C1E` 回退底板；设置窗口保留 25% 色罩，普通卡片/菜单使用 40% 色罩；玻璃不可用时移除色罩并显示不透明主题底板
- 已接线即时刷新：`WidgetWindow.ApplyAppearance/ApplySettings`、`WidgetSettingsWindow.ApplyAppearance`、`ControlCenterWindow.ApplyAppearance`、`GlassMenuWindow.Build`、Dock/MenuBar `ApplyTheme`；Dock 的运行指示点随主题在白/深墨之间切换
- `DockAppsWindow` 新增深浅主题资源：窗口底色、搜索框、列表悬停/选中、图标占位底色与按钮；`DockWindow` / `MenuBarWindow` 的深浅判断改为读取应用主题，而不是 Windows 系统主题
- 版本按迭代规则递增为 **1.0.5beta4**：`Program.VersionText=1.0.5beta4`，csproj NuGet `Version=1.0.5-beta4`、`InformationalVersion=1.0.5beta4`、`AssemblyVersion/FileVersion=1.0.5.4`
- Release 构建与 `dotnet publish ... -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true`：0 错误，仅保留 2 条既有 `QuickSwitchService` 未使用字段警告
- 本地最小产物：`releases\1.0.5beta4\LiquidWidget-1.0.5beta4-windows-x64-portable\LiquidWidget-1.0.5beta4-windows-x64-portable.exe`；**73,163,910 B**；ProductVersion=`1.0.5beta4`，FileVersion=`1.0.5.4`；SHA-256=`97872B9974B8B987E1B34D191BFC397A6202C22520946A01193ACB9053B123F0`
- 最终单文件 `--selftest`：`09268A4D…53B7FB`，SELFTEST OK
- 启动时三组隔离 `--diagnose`（`Default` / `Dark` / `Light`，带 `--only 时钟 --page 2`）：全部退出码 0、5 个窗口、`CLIPPED=0`；`Default` 与 `Dark` 的渲染平均亮度相同，`Light` 明显更亮（如 ControlCenter 平均 RGB 50,45,43 → 103,98,96；WidgetSettings 54,56,60 → 158,160,165）；主题下拉框在 UI 树中可见并显示对应选项
- 最终包再次运行 `Dark` 与 `Light` 隔离诊断：均退出码 0、5 个窗口、`CLIPPED=0`，主题选项匹配
- 文件管理核对：`releases\1.0.5beta4\` 下仅 1 个便携版 exe；本次 `build\publish-1.0.5beta4-x64` 暂存目录和自检临时目录已删除；beta 版不上传远端；旧版本目录与用户正在运行的进程均未改动
- 未做的人工验证：未用真实鼠标在运行中的设置窗口点击主题下拉框完成热切换（热切换由 SaveNow + ApplyAppearance 代码路径覆盖，启动时两次主题渲染已自动验证）

## 1.0.5beta5 设置窗口独立玻璃、MyDockFinder 功能补齐与发布核对

### 设置窗口

- 新增 `GlassLook.SettingsWindow()`（`Transparency 0.86 / Blur 0.76 / Refraction 12 / Edge 14 / Dispersion 0.05 / Highlight 0.42 / Shadow 0 / Tint #FFFFFF`）；`GlassChrome` 在 `settingsSurface` 时始终使用这套固定材质，`ApplyEffects`、`SetCornerRadius`、`ApplyBackdropTint`、`ApplyAccent` 对设置窗口直接跳过
- 设置窗口不再读取外观页的三套搭配、模糊/折射/边沿/高光/色散滑杆、染色、壁纸取色、噪点、暗角、顶部渐变与圆角；`ControlCenterWindow.ApplyAppearance()` 不再改材质或圆角；深/浅主题与 25% 主题色罩仍正常生效
- 窗口尺寸改为按工作区自适应：`Math.Clamp(WorkArea.Width - 40, 800, 960)×Math.Clamp(WorkArea.Height - 40, 720, 840)`；本机 2560×1440 下 UI 树为 **960×840**
- 外观页增加「设置窗口使用独立的轻量玻璃材质」说明

### MyDockFinder 新增功能

- Dock 六档图标效果：`None / Scale / Light / ScaleAndLight / Select / SelectAndLight`，默认 `Scale`；光照/选择效果使用在图标后方的径向蓝色光晕，`DockLayoutMath` 提供归一化与能力判断，设置页新增「Dock 图标效果」下拉框与搜索条目
- 启动台 `LaunchpadWindow`：全屏覆盖整块屏幕（`SetWindowPos` 覆盖工作区限制），7×4 应用网格、`DockInstalledApps` 开始菜单枚举、搜索、上一页/下一页、回车启动首个结果、Esc 关闭、语义化错误回退；Dock 的「应用」入口改为「启动台」，设置页与右键菜单文案同步
- 菜单栏新增 `BtnMonitor`（CPU / 内存实时文本；点击弹出磁盘、网络速率、运行时间面板与任务管理器入口）、`BtnWeather`（缓存或后台刷新温度；点击展开详情并可手动刷新）、`BtnVolume`（系统音量图标；点击打开控制中心音量滑块）；`MenuBarWindow` 设置页新增三个开关及搜索条目
- `MenuBarWindow.UpdateStatusExtras` 每 5 秒采样 `SystemMonitor`，每 15 分钟后台调用 `WeatherService.FetchAsync` 更新 `AppSettings.Weather`；天气/音频失败均静默回退，不阻塞菜单栏

### 构建与验证

- 版本按迭代规则递增为 **1.0.5beta5**：`Program.VersionText=1.0.5beta5`，csproj NuGet `Version=1.0.5-beta5`、`InformationalVersion=1.0.5beta5`、`AssemblyVersion/FileVersion=1.0.5.5`
- Release 构建与 `dotnet publish ... -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true`：0 错误，仅 2 条既有 `QuickSwitchService` 未使用字段警告
- 本地最小产物：`releases\1.0.5beta5\LiquidWidget-1.0.5beta5-windows-x64-portable\LiquidWidget-1.0.5beta5-windows-x64-portable.exe`；**73,172,632 B**；ProductVersion=`1.0.5beta5`，FileVersion=`1.0.5.5`；SHA-256=`6E1CBF85A38B8AE97988AAF28CDF32883F2D9D1199EA2D8820B8720B3FFD9477`
- 最终包 `--selftest`：`09268A4D…53B7FB`，SELFTEST OK
- 最终包隔离 `--diagnose --slot rel1.0.5beta5check --only 时钟 --page 2 --launchpad`（Light 主题、`DockIconEffect=ScaleAndLight`）：退出码 0、**6 个窗口**、`CLIPPED=0`；设置窗口 `960×840`；CPU/内存监视文本在下拉树中；主题为浅色；启动台覆盖 `0,0,2560×1440` 且加载出 28 个应用图标
- 构建版本另跑 Dark + `DockIconEffect=ScaleAndLight` 诊断：退出码 0、6 窗口、`CLIPPED=0`、启动台/主题/监视均存在
- 文件管理核对：`releases\1.0.5beta5\` 仅 1 个便携版 exe；`build\publish-1.0.5beta5-x64` 暂存目录与自检临时目录已删除；beta 版不上传远端，旧版本目录与用户运行中的进程未改动

### 仍未完成（对照 MyDockFinder 全量功能）

- 窗口最小化到 Dock 的 genie 动画、Windows 任务栏/第三方系统托盘图标枚举、文件夹堆栈扇形展开、DWM 窗口缩略图、Stage Manager 独立面板、蓝牙/显示器独立弹层、自定义皮肤/主题商店
- 未用真实鼠标逐项验证 Dock 光照/选择光晕、启动台双击/键盘启动、天气真实网络刷新（网络调用已接入但本轮隔离诊断未等待网络返回）

## 1.0.5beta6 统一「设置」菜单项与本地发布核对

- 菜单栏应用菜单移除「Dock 设置…」「菜单栏设置…」，并把「设置…」改为单个「设置」；`MenuBarActions` 删除对应的 `OpenDockSettings` / `OpenMenuBarSettings` 回调和 App 接线
- `MenuBarActions.OpenSettings` 现在只调用 `WidgetManager.ShowControlCenter()`，不强制定位到「小组件」页
- Dock 图标右键、Dock 板面右键的「Dock 设置…」统一改为「设置」，仍然打开设置窗口的 Dock 页；板面菜单的「应用库…」「显示「应用」入口」同步改名为「启动台…」「显示「启动台」入口」
- 版本按迭代规则递增为 **1.0.5beta6**：`Program.VersionText=1.0.5beta6`，csproj NuGet `Version=1.0.5-beta6`、`InformationalVersion=1.0.5beta6`、`AssemblyVersion/FileVersion=1.0.5.6`
- Release 构建与 win-x64 单文件自包含发布：0 错误，仅 2 条既有 `QuickSwitchService` 未使用字段警告
- 本地最小产物：`releases\1.0.5beta6\LiquidWidget-1.0.5beta6-windows-x64-portable\LiquidWidget-1.0.5beta6-windows-x64-portable.exe`；**73,172,157 B**；ProductVersion=`1.0.5beta6`，FileVersion=`1.0.5.6`；SHA-256=`22A1ED4EEE95E76C1B86EA7D9B521C0117BFDF7FC663903049199A4642A93CFA`
- 最终包 `--selftest`：`09268A4D…53B7FB`，SELFTEST OK
- 最终包隔离 `--diagnose --slot relbeta6 --page 2`（浅色主题，Dock/菜单栏启用）：退出码 0，3 个可见窗口，`CLIPPED=0`，设置窗口 `960×840`
- 文件管理核对：`releases\1.0.5beta6\` 下仅 1 个便携版 exe；本次暂存与自检临时目录已删除；beta 版不上传远端，旧版本目录与运行中的旧实例未改动

## 1.0.5beta7 Dock 紧凑默认与大小/间距设置核对

- `DockLayoutMath` 默认值改为图标 **36 DIP**、间距 **2 DIP**、放大 **1.55×**、范围 **112 DIP**、底边距保持 -5；胶囊内边距 `BarPaddingX 16→10`、`BarPaddingY 11.5→8`
- 默认 Dock 窗口高度由 195 降至 **116 DIP**（`2560×116`），胶囊高度 52 DIP；不再给 128px 放大图标预留 40px 以上的大量顶部空间
- 保留用户自定义：只有旧默认尺寸组（WinIslands 38/9/1.55/141/8 或初版 MyDockFinder 对照 45/3/2.844/144/-5）且五项全部匹配时才迁移到新紧凑默认
- 「设置 → Dock」重新排序：启用 Dock 后首先是「图标大小」「图标间距」滑杆，然后是图标效果、放大倍率、范围、底边距，以及新增的「恢复紧凑默认」按钮；搜索索引新增「Dock 图标大小与间距」
- 在构建版上验证自定义值：`DockIconSize=30 / DockIconSpacing=1` 时 UI 树为 `DockWindow 2560×99`、图标 `30×30`、滑杆回读 `30 DIP` / `1 DIP`，说明设置能真实改变渲染
- 版本按迭代规则递增为 **1.0.5beta7**：`Program.VersionText=1.0.5beta7`，csproj NuGet `Version=1.0.5-beta7`、`InformationalVersion=1.0.5beta7`、`AssemblyVersion/FileVersion=1.0.5.7`
- Release 构建与 win-x64 单文件自包含发布：0 错误，仅 2 条既有 `QuickSwitchService` 未使用字段警告
- 本地最小产物：`releases\1.0.5beta7\LiquidWidget-1.0.5beta7-windows-x64-portable\LiquidWidget-1.0.5beta7-windows-x64-portable.exe`；**73,172,475 B**；ProductVersion=`1.0.5beta7`，FileVersion=`1.0.5.7`；SHA-256=`84778842EDDB4B4D57DFBB5C27463D5B2DDAD907A86B4EF8EAAE54CE2E00F9DB`
- 最终包 `--selftest`：`09268A4D…53B7FB`，SELFTEST OK
- 最终包隔离 `--diagnose --page 5`，settings 使用旧的 45/3/2.844/144/-5：退出码 0、无 `CLIPPED`；DockWindow 为 `2560×116`，图标 `36×36`，滑杆回读 `36 DIP` / `2 DIP`，证明旧未改配置已迁移到紧凑默认
- 文件管理核对：`releases\1.0.5beta7\` 下仅 1 个便携版 exe；本次暂存与自检临时目录已删除；beta 版不上传远端，旧版本目录与运行中的旧实例未改动

## 1.0.5 正式版发布

### 本版新增（相对 1.0.5beta7）

- **流畅度**：Dock 的 `DockRunningApps.Enumerate()` 移到后台线程（`Task.Run`），避免每 2 秒在 UI 线程枚举窗口造成微卡顿；刷新带重入保护，隐藏时跳过执行
- **流畅度**：Dock 悬停放大/居中计算改用 `DockLayoutMath.FillScaleTargets` / `FillCenters` 写入复用数组，不再每帧分配；轨迹时间常数 16 → 20，跟手更快
- **流畅度**：`GlassChrome` 在隐藏窗口时停止抓屏并在 `Deactivate` 中停掉健康检查/自动刷新定时器；`Activate` 只在可见时开启抓屏并重启定时器；WidgetWindow 与 ControlCenter 隐藏时调用 `Deactivate`，显示时恢复
- **后台运行程序图标**：菜单栏「后台应用」弹出列表的每条窗口改为 `FlyAppButton`：24px 软件图标（`DockAppInfo.GetIcon`，缺失时用应用首字母占位）+ 应用名 + 窗口标题，弹出宽度 330 → 370；诊断探针实测 `buttons=14 images=14`
- 版本定为正式 **1.0.5**：`Program.VersionText=1.0.5`，csproj `Version=1.0.5` / `AssemblyVersion=FileVersion=1.0.5.0`

### 正式版构建资产（本地暂存，待上传 GitHub Release）

| 资产 | 大小（字节） | SHA-256 |
| --- | ---: | --- |
| `LiquidWidget-1.0.5-windows-x64-portable.exe` | 73,174,388 | `d136f8c2a1e2c4e7d8945d11e8a3241085523cd38531253f8a1bacfa6a6fc2ef` |
| `LiquidWidget-1.0.5-windows-arm64-portable.exe` | 69,376,958 | `d7c08f9b770c847299ea3ca2cafe94eb3c2350e6399e3f4badfdf2c57fa09296` |
| `LiquidWidget-1.0.5-windows-x64-installer.msi` | 66,392,064 | `f329561fb959f47a38c63cf2eccd7f887c59cbd051b61687ea50c6fe08bd2fb0` |
| `SHA256SUMS.txt` | 336 | — |

### 构建与验证

- Release build：0 错误，2 条既有 `QuickSwitchService` 未使用字段警告
- x64 / arm64 便携版均用 `dotnet publish -c Release -r win-x64|win-arm64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true` 发布成功
- PE Machine：x64=`0x8664`，arm64=`0xAA64`；两个 exe 的 ProductVersion 均为 `1.0.5`、FileVersion `1.0.5.0`
- MSI：`installer\build-installer.ps1 -Version 1.0.5` 退出码 0，输出 66,392,064 B；未在本机执行安装/卸载实跑（避免改动用户已安装环境）
- 正式 x64 资产 `--selftest`：`09268A4D…53B7FB`，SELFTEST OK
- 正式 x64 资产隔离 `--diagnose --slot officialcheck --only 时钟 --page 5 --launchpad --background-apps`（浅色主题、`DockIconEffect=ScaleAndLight`、旧 45/3 Dock 默认）：退出码 0，6 个窗口，`CLIPPED=0`，Launchpad 存在，设置窗口 960×840，Dock 图标 36×36，`background apps: buttons=14 images=14`
- 文件管理：本地 `releases\1.0.5\` 仅保留 x64 便携版文件夹（1 个 exe）；x64/arm64 便携版、MSI 与 SHA256SUMS 放在 `build\release-1.0.5\` 作为 GitHub Release 上传资产，上传并核对后删除暂存与中间目录
- 本轮未重跑 `--perf` 前后帧率对照，流畅度结论来自代码路径与隔离诊断；Dock 悬停和后台列表的真实交互建议在桌面人工复核

### GitHub Release 核对

- Release：`Liquid Widget 1.0.5`，`https://github.com/JudeKwong/LiquidWidget/releases/tag/v1.0.5`；`isDraft=false`、`isPrerelease=false`，并标记为 Latest
- 标签 `v1.0.5` 指向发布提交 `437e29f`，远端 `main` 已同步推送
- 远端资产清单（`gh release view v1.0.5 --json assets`）：

| 资产 | 字节数 | 远端 digest SHA-256 | 本地一致 |
| --- | ---: | --- | --- |
| `LiquidWidget-1.0.5-windows-arm64-portable.exe` | 69,376,958 | `d7c08f9b770c847299ea3ca2cafe94eb3c2350e6399e3f4badfdf2c57fa09296` | 是 |
| `LiquidWidget-1.0.5-windows-x64-installer.msi` | 66,392,064 | `f329561fb959f47a38c63cf2eccd7f887c59cbd051b61687ea50c6fe08bd2fb0` | 是 |
| `LiquidWidget-1.0.5-windows-x64-portable.exe` | 73,174,388 | `d136f8c2a1e2c4e7d8945d11e8a3241085523cd38531253f8a1bacfa6a6fc2ef` | 是 |
| `SHA256SUMS.txt` | 336 | `28c20a24e174db749e4086d5150ba2229fed296183a2fe68d0995fcdd9ff17c3` | 是 |

- 远端 4 个资产齐全、无多余资产；`SHA256SUMS.txt` 中三个安装/便携包哈希与 GitHub API 返回的 digest 一致
- 本地 `releases\1.0.5\` 仅保留 x64 便携版 `LiquidWidget-1.0.5-windows-x64-portable\LiquidWidget-1.0.5-windows-x64-portable.exe`；`build\release-1.0.5`、`build\publish-x64`、`build\publish-arm64`、安装包及 wixpdb 暂存文件在上传核对后删除
- 旧版本目录、用户正在运行的旧实例未结束或改动；没有把配置、账号、密钥或日志写入发布目录/上传

## 1.0.6 正式版发布（首次启动引导）

### 首次启动引导

- 新增 `Shell/OnboardingWindow`（720×620，独立轻量玻璃、24px 圆角、跟随深/浅主题）：标题「欢迎使用 Liquid Widget」，三个独立开关「底部程序坞」「顶部菜单栏」「桌面小组件」，默认并全部勾选，底部主按钮「开始使用」
- `App.OnStartup` 在 `FirstRun=true` 时不再提前 `RestoreVisible()` / `SyncDockWindows()`，也不再把 `FirstRun` 立刻写成 false；改为空闲时显示 OnboardingWindow
- 点击「开始使用」：`FirstRun=false`，写入 `DockEnabled` / `MenuBarEnabled`；桌面小组件开启时启用默认五张（时钟、系统监控、天气、便签、日历），关闭时全部 25 张都不启用；`SaveNow` 触发 Dock/菜单栏创建，随后 `RestoreVisible` 显示卡片
- 直接关闭 / Esc / Alt+F4（没有点「开始使用」）视为暂不启用任何功能，但仍写入 `FirstRun=false`，之后可在设置里重新开启
- 旧用户 `FirstRun=false` 不会看到引导；`--settings` 仅在非首次启动时打开设置窗口
- 诊断辅助参数 `--onboarding-accept`（700ms 后自动点击）只用于隔离验收

### 构建资产（本地暂存，待上传 GitHub Release）

| 资产 | 大小（字节） | SHA-256 |
| --- | ---: | --- |
| `LiquidWidget-1.0.6-windows-x64-portable.exe` | 73,177,278 | `7952398b7d30e35ebece5eabdc579e9a4b3583aad73e2893ac64b8d45a1d683e` |
| `LiquidWidget-1.0.6-windows-arm64-portable.exe` | 69,379,616 | `31c8a838011243e129ea93b68c72d069aef49a9c2711fe8a1bbf83926eb639bd` |
| `LiquidWidget-1.0.6-windows-x64-installer.msi` | 66,396,160 | `08b96e7506c93af7443eca7c89ab3349ceed8d4f9a74d1cbc04672ecca93930d` |
| `SHA256SUMS.txt` | 336 | `4180c496f0309da800bc9943be19530d04c434ef103024de96d65ca257a02ae4` |

### 构建与验证

- 版本定为 **1.0.6**：`Program.VersionText=1.0.6`，csproj `Version=1.0.6` / `AssemblyVersion=FileVersion=1.0.6.0`
- Release build、x64 / arm64 单文件自包含发布、MSI（`installer\build-installer.ps1 -Version 1.0.6`）：0 错误，2 条既有 `QuickSwitchService` 未使用字段警告；PE Machine 分别为 `0x8664` / `0xAA64`
- 正式 x64 资产 `--selftest`：通过
- 正式 x64 资产首次启动界面诊断（临时配置仅 `FirstRun=true`）：退出码 0、2 个窗口、`CLIPPED=0`，OnboardingWindow 存在，三个开关的自动化名称 `底部程序坞开关` / `顶部菜单栏开关` / `桌面小组件开关` 均在 UI 树中
- 正式 x64 资产确认流程诊断（`FirstRun=true` + `--onboarding-accept`）：退出码 0、8 个窗口、`CLIPPED=0`；OnboardingWindow 已关闭，DockWindow / MenuBarWindow / 默认五张卡片全部出现；写盘的设置 `FirstRun=False DockEnabled=True MenuBarEnabled=True widgets=clock,system,weather,notes,calendar`
- 本地最小产物：`releases\1.0.6\LiquidWidget-1.0.6-windows-x64-portable\LiquidWidget-1.0.6-windows-x64-portable.exe`；本地不含安装包/arm64/校验文件；发布后删除暂存与中间文件
- MSI 未在本机执行安装/卸载实跑；引导窗口未用真实鼠标逐项点击（自动诊断已覆盖显示与确认逻辑）

### GitHub Release 核对（1.0.6）

- Release：`Liquid Widget 1.0.6`，`https://github.com/JudeKwong/LiquidWidget/releases/tag/v1.0.6`；`isDraft=false`、`isPrerelease=false`，已标记 Latest
- 标签 `v1.0.6` 指向发布提交 `818cd6e`，远端 `main` 已推送
- 远端资产（`gh release view v1.0.6 --json assets`）：

| 资产 | 字节数 | 远端 digest SHA-256 | 本地一致 |
| --- | ---: | --- | --- |
| `LiquidWidget-1.0.6-windows-arm64-portable.exe` | 69,379,616 | `31c8a838011243e129ea93b68c72d069aef49a9c2711fe8a1bbf83926eb639bd` | 是 |
| `LiquidWidget-1.0.6-windows-x64-installer.msi` | 66,396,160 | `08b96e7506c93af7443eca7c89ab3349ceed8d4f9a74d1cbc04672ecca93930d` | 是 |
| `LiquidWidget-1.0.6-windows-x64-portable.exe` | 73,177,278 | `7952398b7d30e35ebece5eabdc579e9a4b3583aad73e2893ac64b8d45a1d683e` | 是 |
| `SHA256SUMS.txt` | 336 | `4180c496f0309da800bc9943be19530d04c434ef103024de96d65ca257a02ae4` | 是 |

- 远端 4 个资产齐全、无多余资产；`SHA256SUMS.txt` 中三个包哈希与 GitHub API digest 一致
- 本地 `releases\1.0.6\` 仅保留 x64 便携版文件夹（1 个 exe）；`build\release-1.0.6`、`build\publish-x64`、`build\publish-arm64`、MSI 与 wixpdb 暂存文件在上传核对后删除
- 旧版目录与正在运行的旧实例未改动；没有把配置、账号、密钥或日志写入发布目录/上传
- 工作区另有 `website/` 的并行改动（非本次引导功能与发版内容），保持未暂存、未提交，未覆盖

## 官网同步 1.0.6 与首次启动引导

- `website/index.html` 新增 `#first-run`「先问三件事，再开始用」版块：说明首次启动分别询问 Dock、顶部菜单栏、桌面小组件，三项默认全开、可单独取消、关闭或 Esc 暂不启用、之后可在设置中修改；含三项勾选引导窗口示意
- 同步更新：导航加入「首次启动」、首屏文案与舞台说明、桌面外壳文案（1.0.6 正式版 / 紧凑 Dock / 六档效果 / 启动台 / 菜单栏监视天气音量与软件图标）、25 卡说明、1.0.6 更新亮点、下载区版本兜底、SEO/OG/Twitter 描述、JSON-LD `softwareVersion=1.0.6` / `featureList` 与 FAQ 条目
- 一并纳入此前工作区已有的官网 SEO、FAQ 与 `404.html` 改进（未覆盖其内容）
- 本地校验：HTML 重复 ID 0、缺失锚点 0、缺失 SVG 符号 0、缺失静态文件 0；JSON-LD 可解析；`node --check website/app.js` 通过；Playwright 在 1280px 与 390px 视口下 `scrollWidth == innerWidth`（无横向溢出），引导示意窗口宽 470 / 350px
- 站点改动提交 `87c37b5`（`site: 官网同步 1.0.6 与首次启动引导`）并推送 `main`
- Cloudflare Pages 部署：`npx wrangler pages deploy website --project-name liquid-widget --branch main` 成功（新部署 `https://203e7d6d.liquid-widget.pages.dev`）
- 线上核对：`https://liquidwidget.judekwong.com/?v=1.0.6-check` 与 `https://liquid-widget.pages.dev/?v=1.0.6-check` 均返回 200；HTML 含「先问三件事」与 `1.0.6`，不再含「1.0.5 测试版」；线上 `styles.css` 返回 200 并含 `.onboarding-grid` 规则

## 1.0.7 正式版发布（菜单栏完善、Dock 图标与液态玻璃性能）

### 菜单栏与右键菜单

- 新增 `DockSystem/UI/MenuDismissMonitor`：统一监听已打开的 WPF `ContextMenu`，新一次鼠标按下落在弹层内部时保留、落在 `MenuBarWindow` 本体时交给菜单栏的悬停/点击逻辑、其余位置全部收起；`GlassMenuStyler.CreateMenu` 已自动挂接
- `MenuBarWindow` 的 20ms 光标轮询扩展为：无菜单时悬停按钮预热，菜单打开时悬停切换到另一按钮、点击菜单栏空白或再次点击当前按钮收回；`CloseActiveMenu()` 统一关菜单
- 自绘 `GlassMenuWindow`（Dock / 卡片 / 托盘 / 输入框右键菜单）新增 25ms 外部点击监听：新按下不在主菜单或子菜单窗口句柄内即 `HideMenu`
- 菜单栏空闲时 `PreloadFlyouts()` 预建 9 个详情面板并 `ApplyTemplate()`，网络面板提前扫描 Wi‑Fi；悬停 `WarmFlyoutForButton` 预热对应内容，`ShowFlyout` 在有效期（网络/后台应用 20s，其余 5s）内复用预热内容并移除时间戳
- 新增「蓝牙」状态项与详情面板（开关、蓝牙和设备设置、发送/接收文件），`MenuBarShowBluetooth=true` 默认显示，可在「设置 → 菜单栏」关闭
- 「声音」独立面板：状态、静音、音量滑杆、默认输出设备列表、切换输出设备、声音设置；此前音量按钮直接打开控制中心
- 网络面板新增 Wi‑Fi 开关；控制中心、CPU/内存监视、天气、后台应用列表（带软件图标）保留

### Dock 图标与帧循环

- `DockLayoutMath` 默认值改为图标 **34 DIP**、间距 **6 DIP**，`AppSettings.EnsureDefaults` 将旧的 36/2/1.55/112/-5 组合自动迁移到 34/6；Dock 设置页文案同步
- 新增 `DockIconAdapter`：按 `ImageSource` 弱引用缓存像素分析；四角不透明（最大 alpha ≥ 32）按 `size*0.22` 圆角裁剪；四角透明且主体覆盖不足 78% 时裁掉透明留白并放到中性灰圆角底板（内缩 76%）；已自带轮廓的原样显示。Dock、启动台（58px）与后台应用列表（24px）统一使用
- 自定义图标：`AppSettings.DockCustomIcons`（忽略大小写）+ `DockAppInfo.SetCustomIcons`；Dock 右键「更换图标…」支持 ico/png/jpg/jpeg/bmp/webp，「恢复默认图标」移除映射；映射变化清空图标缓存，失败回退 exe 图标，`.ico` 选最大帧，其他格式 `BitmapImage` OnLoad+Freeze
- `DockAppInfo.GetIcon` 缓存键含自定义路径与文件最后写入时间；App 启动与保存时同步映射
- Dock 图标根改为 `TransformGroup(ScaleTransform, TranslateTransform)` 并设 `RenderTransformOrigin=(0.5,1)`；每帧只更新 `Translate` 与 `Scale`，`Canvas.Left/Top` 仅在尺寸/窗口宽度变化时设置；修正了初始 `BaseLeft=NaN` 导致守卫永不落位的问题，并保护悬停标签只在换图标时 `Measure`
- `RefreshRunningApps` 重入时排队一次刷新；拖拽沿用同一变换，落点不再每帧设置 Canvas 坐标

### 液态玻璃与唯一硬件加速

- `LiquidGlassLayer` 新增 `RedrawBurstMs`（默认 700，0 表示不进入 16ms 快循环），`RequestRedraw` 与 `OnRenderSizeChanged` 按它设置快循环截止时间
- `GlassChrome` 设置窗口（960×840）设 `RedrawBurstMs=0` 且 `IdleIntervalMs`：构造 1400、软件模式 2800；`OnActivated` 1400/2800 且不再 `RequestRedraw` 触发快循环；`OnDeactivated` 6000/10000
- WPF 右键菜单玻璃 `IdleIntervalMs=90`、`RedrawBurstMs=220`；自绘玻璃菜单显示完成后 `IdleIntervalMs=600`、`RedrawBurstMs=0`
- `GlassChrome.PatchBackdrop` 先做屏幕矩形重叠快检，无重叠时直接返回，不取 Z 序也不生成 `RenderTargetBitmap` 快照
- 唯一 `HardwareAcceleration` 开关（`GpuInfo` / `Program.WantsHardwareAcceleration`，默认 true）继续控制 WPF 进程 `ProcessRenderMode`；新增 `GpuInfo.Requested` 判定：`GlassChrome.Activate` 与 `GlassMenuStyler.AttachGlass` 在关闭时直接回退不透明轻量外观，所有菜单/菜单栏/Dock/设置共用同一开关；设置页文案明确「唯一开关」；无新增第二个开关
- 逐像素折射公式未改；`--selftest` 金色哈希仍为 `09268A4DD95E087A65E4130C68B001BE6A427908A4B26D1144015B6F6B53B7FB`

### 构建与隔离验证

- 版本定为 **1.0.7**：`Program.VersionText=1.0.7`，csproj `Version=1.0.7` / `InformationalVersion=1.0.7` / `AssemblyVersion=FileVersion=1.0.7.0`
- `dotnet build LiquidWidget.sln -c Release`：0 错误，仅 2 条既有 `QuickSwitchService._wifiPresent/_btPresent` 未使用字段警告；x64、arm64 `dotnet publish -r win-x64|win-arm64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true` 成功；`installer\build-installer.ps1 -Version 1.0.7` 成功
- PE Machine：x64 `0x8664`、arm64 `0xAA64`；正式 x64 便携版 `FileVersion=1.0.7.0`、`ProductVersion=1.0.7`、`--selftest` 通过
- 旧默认迁移隔离诊断（临时配置 `DockIconSize=36, DockIconSpacing=2`）：输出 `dock: icon=34 spacing=6`；UI 树 13 个根图标均 34×34，X 依次 1023、1063、1103…（间距 40 DIP = 34 + 6），背景胶囊 534×50 位于 1013
- 菜单预加载隔离诊断：`flyouts: menus=15 templated=15 warm=1 networkWarm=True`（15 = 既有 6 个菜单 + 9 个详情面板）；`--probe-menus`：`opened=True onBarDismiss=False onDockDismiss=True`、`activeOpenAfterOutside=False`，覆盖由 `MenuBarWindow` 打开网络面板、菜单栏本体保留、Dock/外部窗口触发收起及已打开菜单确实关闭
- 自定义图标隔离诊断（notepad→不透明洋红方块 PNG、mspaint→透明底橙色小方块 PNG、explorer→青色 `.ico`）：`customIcons=3`；Dock PNG 像素抽样：洋红方块角点 `(54,53,55)` 为 Dock 底色、内部 `(230,30,160)`、中心白色，证明圆角裁剪；透明小方块角点底色、近角 `(74,78,87)` 为中性灰圆角底板、中心橙红 `(255,69,0)`，证明自动底板与内缩；`.ico` 内部青色 `(0,128,128)`、中心黄色，证明 `.ico` 解码与裁剪
- 关闭硬件加速隔离诊断（`HardwareAcceleration=false`）：`render: … 已关闭硬件加速 · 硬件加速=关`；`dock: icon=34 spacing=6`；Dock 回退底色 alpha=255；菜单仍完成预加载（`menus=15 templated=15 warm=1 networkWarm=True`）
- 正式 x64 发布资产隔离诊断（settings2，3 个自定义图标）：退出码 0；`FileVersion=1.0.7.0`；`customIcons=3`、`menus=15 templated=15 warm=1 networkWarm=True`、`opened=True onBarDismiss=False onDockDismiss=True activeOpenAfterOutside=False`、`background apps: buttons=9 images=9`、`progress=1 shown=True`
- 诊断辅助：新增 `--probe-flyouts`、`--probe-dock`、`--probe-menus`；`UiDump` 遍历窗口前先 `UpdateLayout()`，避免刚重建的图标报告 0,0
- 官网本地校验：HTML 重复 ID 0、缺失锚点 0、缺失 SVG 符号 0；JSON-LD 可解析且 `softwareVersion=1.0.7`；`node --check website/app.js` 通过；CSS 花括号 337/337；`git diff --check` 无问题
- **未做真实鼠标逐项点击**：尝试 Computer Use 附加隔离实例时审批超时，按规则未重试；改以 `--probe-menus` 验证菜单打开、分类与关闭逻辑，未对用户桌面发送任何合成点击。此前旧设置窗口/独立验收也未覆盖真实鼠标操作
- **未实测帧率数值**：未在 90/120/144Hz 屏幕上采样实际 FPS；动画仍由 `CompositionTarget.Rendering` 跟随显示器合成帧率，60Hz 屏物理上限为 60fps，软件无法超过
- **MSI 未在本机执行安装/卸载实跑**（避免改动已安装环境）；只验证构建成功与文件哈希
- 未新增 HLSL / GPU 计算着色器；玻璃逐像素折射仍为 CPU 合成

### 构建资产（上传 GitHub Release 后已清理暂存）

| 资产 | 大小（字节） | SHA-256 |
| --- | ---: | --- |
| `LiquidWidget-1.0.7-windows-x64-portable.exe` | 73,191,383 | `6fb722836c173b1c6a7b26afefce902628684f7fb0c14ba217a03d9144f1facc` |
| `LiquidWidget-1.0.7-windows-arm64-portable.exe` | 69,393,999 | `b9e73d92f3888ee34099253fac5aafaf89c1d80dbb5ba5dafa64bd683bab66e4` |
| `LiquidWidget-1.0.7-windows-x64-installer.msi` | 66,424,832 | `136c17637adf9dac0a20366cb4f576d9221510b1768c82d692fd5f40df96a0ba` |
| `SHA256SUMS.txt` | 333 | `b279387b3e6d1f9578d60022c88fb8803ef07605f67975dc3f1d59ab3cfe4f09` |

### GitHub Release 核对（1.0.7）

- Release：`Liquid Widget 1.0.7`，`https://github.com/JudeKwong/LiquidWidget/releases/tag/v1.0.7`；`isDraft=false`、`isPrerelease=false`，`releases/latest` 返回 `v1.0.7`
- 标签 `v1.0.7` 指向发布提交 `0c81637dc8d14008dbe47a0007c9d3c0167f291f`（`Release 1.0.7: menu dismissal, preload, Dock icons and glass performance`），远端 `main` 已推送
- 远端资产（`gh release view v1.0.7 --json assets`）：

| 资产 | 字节数 | 远端 digest SHA-256 | 本地一致 |
| --- | ---: | --- | --- |
| `LiquidWidget-1.0.7-windows-arm64-portable.exe` | 69,393,999 | `b9e73d92f3888ee34099253fac5aafaf89c1d80dbb5ba5dafa64bd683bab66e4` | 是 |
| `LiquidWidget-1.0.7-windows-x64-installer.msi` | 66,424,832 | `136c17637adf9dac0a20366cb4f576d9221510b1768c82d692fd5f40df96a0ba` | 是 |
| `LiquidWidget-1.0.7-windows-x64-portable.exe` | 73,191,383 | `6fb722836c173b1c6a7b26afefce902628684f7fb0c14ba217a03d9144f1facc` | 是 |
| `SHA256SUMS.txt` | 333 | `b279387b3e6d1f9578d60022c88fb8803ef07605f67975dc3f1d59ab3cfe4f09` | 是 |

- 远端 4 个资产齐全、无多余资产；`SHA256SUMS.txt` 中三个包哈希与 GitHub API digest 一致
- 本地 `releases\1.0.7\` 仅保留 x64 便携版文件夹（1 个 exe，73,191,383 B）；`build\release-1.0.7`、`build\publish-x64`、`build\publish-arm64`、MSI 与 wixpdb 暂存已在上传核对后删除；未改动 1.0.6 目录
- 未向发布目录或上传写入配置、账号、密钥、日志

### 官网同步 1.0.7

- `website/index.html`：版本号与 JSON-LD `softwareVersion` 改为 1.0.7；`featureList` 新增「图标自动圆角与自定义 Dock 图标」「菜单栏预加载与外部点击收回」；桌面外壳 Dock 文案改为 34px/6px、自动圆角与右键换图标；更新亮点改为 1.0.7 的菜单外部收回、菜单栏预加载、Dock 图标、Dock 流畅度、液态玻璃性能与唯一硬件加速开关
- 同步 `website/sitemap.xml` 的 `lastmod=2027-01-01`、`website/README.md` 的版本说明
- 站点提交 `9654757`（`site: 官网同步 1.0.7 菜单、Dock 图标与玻璃性能`）并推送 `main`
- Cloudflare Pages：`npx wrangler pages deploy website --project-name liquid-widget --branch main` 成功（新部署 `https://ee9a8a53.liquid-widget.pages.dev`）
- 线上核对：`https://liquidwidget.judekwong.com/?v=1.0.7-check` 与 `https://liquid-widget.pages.dev/?v=1.0.7-check` 均返回 200、41,636 B；HTML 含 `1.0.7`、`34px 图标` 与「菜单外部点击收回」，不含 `1.0.6` 与 `36px 图标`；线上 `styles.css` 返回 200 且含 `.onboarding-grid`；随机路径返回 404 与自定义 404 文案
