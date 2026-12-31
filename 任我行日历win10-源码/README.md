# 任我行日历 Win10/11 版 2.2.1（源码工程）

基于「龙日历win10.exe」（v6.8.7，.NET 8 WinForms 单文件）反编译工程重构，
按 5 张界面截图融合「多功能日历」的**日程**与**桌面事项清单**功能。

## 构建与发布（单文件）

```bash
dotnet publish 任我行日历win10.csproj -c Release -r win-x64 --self-contained false \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
# 产物: publish/任我行日历win10.exe（约 5.4MB，需系统已装 .NET 8 Desktop Runtime）
```

依赖：.NET 8 SDK + WindowsDesktop 8.0 运行时；`libs/` 内备齐 NAudio / System.Speech 等 DLL。
图标：`app.ico`（=Calendar.ico）；当前版本 **2.2.1**（`Properties/AssemblyInfo.cs`：AssemblyVersion/FileVersion 2.2.1.0、InformationalVersion 2.2.1），与兼容版、Win7 版统一。本工程同时用 `-p:Win7Edition=true` 编译出 Win7 专用版。

## 已实现的融合功能（对应截图）

| 文件 | 内容 |
| --- | --- |
| `YunCal/CalendarPanel.cs` | **日期右键菜单**（截图1）：`设置日程` / `查看当日日程` / `回到今天`（`DayMenu`，tab0 日期格上右键触发） |
| `YunCal/SchedulePanel.cs` | **日程面板**（截图2/3）：日期标题+农历/节日副标；时间输入(HH:mm:ss，可勾全天)、颜色下拉(蓝红橙绿紫灰)、内容输入(必填)、添加；「全部日程·按时间排序」列表（当日分组、色条、时间、标题、删除×，双击编辑） |
| `YunCal/ScheduleReminderForm.cs` | **日程提醒窗口**（截图4）：逐条 [发送到清单][稍后10分钟][确认完成]；底部 [全部稍后10分钟][全部完成]；稍后/已完成状态记忆；`ScheduleLog` 完成后归档到 `schedule-log.json` |
| `YunCal/DeskTodoForm.cs` | **桌面事项清单窗口**（截图5）：标题栏 [顶][导出][+][↑][↓][✕]；条目列表（双击编辑）、双击空白新增、底部提示条、可拖动/拉伸；导出 txt 到桌面 |
| `YunCal/ScheduleBridge.cs` | 日程 ↔ 事项 双向关联：`SendToTodo`（写入 TodoStore，Title=「标题（日期 星期 时间）」，记录关联）；`CreateEventFromTodo` |
| `YunCal/TodoEditForm.cs` | 事项编辑/新增对话框（标题/备注/截止/优先级/重要） |
| `YunCal/CalEvent.cs` / `TodoItem.cs` | 融合字段：日程 `Color`（颜色）、`State`（pending/done）、`TodoId`（关联事项）；事项 `EventId`/`Source`；旧数据兼容 |
| `YunCal/AppCore.cs` | 菜单入口「日程面板」「桌面事项清单」；`CheckReminders` 到点改弹 `ScheduleReminderForm`（稍后/已完成后不重复弹） |
| `YunCal/Paths.cs` | 数据目录 `%APPDATA%\RWXCalendarWin10`（与 win7 版 / 龙日历隔离） |
| `YunCal/Program.cs` 等 | 单实例互斥体/事件/共享内存改 `RWXCalendarWin10_*`，避免与本机龙日历冲突 |

## 数据兼容

- 沿用龙日历的 `events.json` / `todos.json` 结构，新增字段均有默认值；
- 日程完成后写 `schedule-log.json`；发送到清单后 `TodoItem.Source="event"`。

## 2026-12-25 修复记录（2.0.0 修订）

| 问题 | 根因 | 修复 |
| --- | --- | --- |
| 日程到点没有右下角弹窗 | `Remind` 是 `[JsonIgnore]` 且日程面板新建日程没设 `Remind=true`；`CheckReminders` 也不检查 `Remind`，`Fired` 已记录却因条件不满足而 `continue` | `CalEvent.Remind` 改为可序列化字段（默认 `true`）；`CheckReminders` 到点把 `Remind=true` 并跳过 `State=done`；`ScheduleReminderForm` 改为 **右下角** 弹出并按屏工作区定位；`ShowFor` 合并多条提醒；新增稍后提醒队列（`TakeDueSnoozes` 每秒轮询）；到点只弹新窗口，删掉会叠加的旧 ReminderToast |
| 桌面事项清单窗口打不开（"代码不全"） | ① `DoAction` 的 `"desktodo"`（长度 8）被错放进 `case 6` 分支，菜单永远走不到；② `ResizeGrip` 构造里 `BackColor = Color.Transparent` 抛 `ArgumentException`，窗口构造即崩 | `desktodo` 移入 `case 8` 的 `d` 分支（与 `datetime` 合并）；`schedule` 同样从 `case 7` 移入 `case 8`；`ResizeGrip.BackColor` 改用窗口背景色；`TodoEditForm` 标题 `isNew` 被覆盖的 bug 修正；`TodoStore.Changed` 触发清单自动刷新；删除 `Row` 里重复的 `MouseDoubleClick` |
| 时钟样式没完全替换系统时钟 | 系统时钟模式靠 `longrl4.dll` 钩 `GetTimeFormatW/GetDateFormatW` 自定义文字，**Win11 新任务栏（XAML）不调用这两个 API**，系统仍显示默认 `HH:mm:ss` | `SysClock.Apply` 在 `Win11Native()` 时调用新增的 `ApplyWin11Formats`：把自定义两行格式写入 `HKCU\Control Panel\International` 的 `sShortTime/sTimeFormat/sShortDate` 并广播 `WM_SETTINGCHANGE`（原值记入 `S.SysBackup`，退出/还原时走 `RestoreFormats`）；`ClockRect` 在 Win11 下把命中矩形放宽到「时钟文字+图标」整块，左键/右键点时钟均命中本程序 |

验证（本机 Win11）：到点提醒弹右下角窗口（实测 20 秒后自动弹出）；`todos.json` 写入正常、`+` 新增/导出/列表都可用；系统时钟显示 `11:30 周五 / 12月25日 十七 ☁` 两行自定义样式；右键点时钟弹出本程序菜单（含「桌面事项清单」入口）；左键点时钟弹出日历面板。

## 2026-12-25 第二轮修复（样式/误触拖动/首次位置 + 到点弹窗）

| 问题 | 根因 | 修复 |
| --- | --- | --- |
| 桌面事项清单显示不全 | ① 提示条 `_hint` 先于 `Dock=Fill` 的 `_list` 加入 `Controls`，被列表整块盖住不可见；② 标题栏按钮用固定坐标+`AutoSize`，「导出」被裁成「导」、右端按钮贴边溢出；③ 行内删除 `✕` 写死 `x=290` 在 320 宽窗口越界；④ 无边框窗口无描边，看起来缺一圈；⑤ 提示条 `Dock=Bottom` 被拉成整条 | 重写 `DeskTodoForm`：按钮用固定尺寸并从右向左排布（`PlaceBarButtons`）；提示条居中固定尺寸 `220×26` 并 `BringToFront()`（`PlaceHint`）；行删除按钮锚定右侧、文本列自适应宽度；自绘 1px 淡蓝边框与斜纹缩放手柄 |
| 鼠标经过清单窗口就吸附并拖动窗口 | 旧代码在标题栏 `bar` 上挂了 `MouseDown/MouseMove` 改 `Location`，却只在 `_hint.MouseUp` 复位 `_drag`；`_drag` 残留后鼠标只要在窗口上移动就持续改 `Location`（吸附式拖动） | 删除标题栏与提示条的拖动逻辑（仅保留右下角手柄拉伸），窗口位置固定；手柄改为 `Capture` + `OnMouseCaptureChanged` 复位，杜绝状态残留 |
| 清单首次出现不在右上角 | `StartPosition = CenterScreen` | 改为 `Manual`，`OnShown` 里按**主屏工作区**右上角定位 `Location=(wa.Right-Width-12, wa.Top+12)`，并保证窗口不超出工作区 |
| 到点日程偶尔不弹右下角窗口 / 仍弹旧的小提示条 | `CheckReminders` 只在 `now.Second % 5 == 0` 时处理 `EventStore` 日程，且 `Fired` 记录与窗口弹出耦合；`Ics.On` 分支到点仍弹 `ReminderToast` 叠加 | 新增 `CheckDueWindowReminders(now)` 每秒检查 `EventStore.All`（`Remind` 且非 `done`、`OccursOn(today)`、到点 10 分钟内），按 `Id|yyyy-MM-dd` 去重后统一 `ScheduleReminderForm.ShowFor` 并语音；`Ics` 到点也改走同一窗口；老 5 秒循环只登记 `Fired` |
| 提醒窗口按钮可能越界/被裁 | 固定坐标写死；点击后立即 `Rebuild()` 在按钮自身事件里销毁自身；`Screen.FromPoint(Cursor.Position)` 跟随鼠标所在屏 | `PlaceFixed()` 按客户区重排关闭/音乐/列表/底部按钮；点击后 `BeginInvoke(Rebuild)` 延迟重建；`_openSlot()` 固定贴主屏工作区右下角，`Shown` 时再定位并 `Activate/BringToFront` |

实机验证（Win11 1920×1080，本机）：
- 菜单打开「桌面事项清单」→ 窗口 `(1588,12) 320×400`（工作区右上角，右边距 12、上边距 12）；四组标题栏按钮、居中提示条、右下角手柄、行尾 `✕` 全部完整可见，`导出` 不再被裁。
- 鼠标扫过标题栏/底边并按住标题栏移动 120px：窗口坐标不变（hover 与按住拖动均 `MOVED=False`）。
- 点击 `+` 弹出「新增事项」，输入并保存后列表出现条目、`todos.json` 写入；点击行尾 `✕` 条目删除；标题栏 `✕` 关闭窗口。
- 日程到点（`12:00:18` 到点、`12:00:34` 窗口已弹出）：右下角 `(1438,640) 470×380` 弹出「日程提醒」，三条卡片按钮 + 底部两按钮齐全；点「确认完成」→ `State=done`、`schedule-log.json` 追加归档、窗口关闭；另一条到点后点「发送到清单」→ `todos.json` 出现带日期时间条目、窗口保留；点「稍后10分钟」→ 窗口关闭、日程保持 `pending`（稍后队列 10 分钟后重弹）。
- 交付物：根目录 `任我行日历win10.exe`（5,431,138 字节，sha256 `f97d1809…`），旧版备份 `任我行日历win10.exe.bak-2.0.0-r1`。

## 2026-12-25 第三轮改进（版本号 1.0.3）

| 需求 | 改动文件 | 说明 |
| --- | --- | --- |
| 提醒弹窗：语音播完且用户未操作 → 循环提示音 | `YunCal/Chime.cs`、`YunCal/SoundQueue.cs`、`YunCal/ScheduleReminderForm.cs` | `Chime.StartLoopBeep/StopLoopBeep/SetLoopGate` 新增循环提示音（`SystemSounds.Asterisk`，1.6s 间隔，可取消）；`SoundQueue.Busy` 统计队列待办；提醒窗口 `ArmLoopBeep()` 在语音队列空闲后才放行提示音（最长等 90s）；用户任何操作/关闭窗口/稍后/发送/完成/静音即 `StopLoopBeep()` 停止 |
| 发送到清单：按钮显示「已发送到清单」；再次弹窗不重复发送；同时弹出并置顶桌面事项清单 | `YunCal/ScheduleReminderForm.cs`、`YunCal/ScheduleBridge.cs`、`YunCal/AppCore.cs`、`YunCal/DeskTodoForm.cs` | `SendToTodo` 改为按 `TodoId`/`EventId`/`Note` 反查去重，发送后 `State="todo"`+`TodoId` 落盘；`IsSentToTodo(ev)` 判断是否已发送；已发送条目的按钮文案「已发送到清单」且禁用；`CheckDueWindowReminders` 跳过 `State=="todo"`/已发送/已完成/已稍后；点击发送后 `DeskTodoForm.ShowOnce(S, bringToFront:true)` 弹清单并 `SetForegroundWindow`+`BringToFront` |
| 排序：先按等级，再按最新加入且无等级的排最上 | `YunCal/TodoStore.cs` | `Sorted` 改为 `Done → Priority 降序 → (Created>0?Created:Updated) 降序 → 截止日期`；桌面事项清单与「待办」页共用该排序 |
| 清单提示条：无边框、灰色半透明、置于弹窗下方 | `YunCal/DeskTodoForm.cs` | 新增 `HintLabel` 自绘控件（无边框、淡灰半透明底 `ARGB(215,245,247,250)` + 半透明灰字），`PlaceHint()` 贴窗口底部居中（`高度-26-10`）并 `BringToFront()` |
| 日程视图悬停显示完整内容预览 | `YunCal/ViewsForm.cs` | 新增 `PreviewTip` 浮窗（`WS_EX_NOACTIVATE` 不抢焦点）+ `HoverInfo`；周视图每次 `Paint` 重建 `_weekHits` 命中表，`_hoverTimer`（160ms 轮询）+ `MouseMove` 双通道判断悬停；`ShowTip` 在鼠标旁显示标题/时间/重复/来源/备注并自动避开屏幕边缘；「日程列表」页 `ListHover` 同样支持悬停行预览 |
| 常规对话框默认勾选「开机自动启动」 | `YunCal/AppSettings.cs` | `FixAutoStartPath()` 在无 `Run\YunCal` 记录（首次运行）时调用 `AutoStart = true` 写入自启并打开 `StartupApproved`；常规页 `_startup.Checked = AppSettings.AutoStart` 即默认勾选 |
| 「关于」新增「最新版检查」按钮 | `YunCal/AboutForm.cs` | 新增 `UpdateChecker`（依次查 GitHub `rwxpc/RWX-Calendar` 的 `releases/latest` → `releases` → `tags` → 仓库信息，版本比较及页面链接）；关于窗口底部加「检查最新版」按钮与结果标签（发现新版本可点击打开发布页） |
| 版本号改 1.0.3 | `Properties/AssemblyInfo.cs` | `AssemblyVersion 1.0.3.0` / `FileVersion 1.0.3.0` / `InformationalVersion 1.0.3` |

实机验证（Win11 1920×1080）：
- 到点弹「日程提醒」→ 点「发送到清单」→ 按钮变「已发送到清单」（禁用），同时「桌面事项清单」窗口弹出并置顶；再点无效不重复写入（`todos` 仅 1 条）。
- 清单窗口排序：`高等级 → 中等级 → 低等级 → 无等级(最新在前)`；提示条变为无边框灰色半透明并位于窗口底部。
- 日程视图「日程列表」页悬停行出现完整内容预览浮窗（周视图命中代码同一套，已接入 `_hoverTimer` 轮询兜底）。
- 关于窗口显示「版本 1.0.3」与「检查最新版」按钮；本机点检查因 github 未建仓库/网络受限提示「仓库尚未创建或暂无发布（rwxpc/RWX-Calendar）」，联网正常时会显示最新版本。

交付：根目录 `任我行日历win10.exe`（5,447,522 字节，sha256 `c6fc63bb…`）；旧版备份 `任我行日历win10.exe.bak-1.0.3-r0`。GitHub 仓库 `rwxpc/RWX-Calendar` 尚未创建，待后续同步。

## 2026-12-25 第四轮改进（1.0.4 拟，未改版本号）

| 需求 | 改动文件 | 说明 |
| --- | --- | --- |
| Win7 下系统时钟样式未被替换（疑似 longrl4.dll） | `YunCal/SysClock.cs` | ① 新增 `IsLegacyTray()`：检测 Win7/Vista 经典任务栏（`Shell_TrayWnd→TrayNotifyWnd→TrayClockWClass` 可见）；② `Apply` 在该分支**跳过** `ClockHook.Ensure/Publish`（longrl4.dll 注入在 Win7 经典任务栏上无效且可能被安全软件拦），改为与 Win11 相同的「系统格式」路线：新增 `ApplySystemFormats(S,text,text2)` 写 `HKCU\Control Panel\International` 的 `sShortTime/sTimeFormat/sShortDate` 并广播 `WM_SETTINGCHANGE`（同时发 `TraySettings` 与 `intl`，系统时钟自己渲染两行自定义文字，完全不依赖 DLL）；③ `CheckShown/Verify` 也从「仅 Win11」放宽到「Win11 或经典任务栏」，Win7 上未生效时可自动转覆盖模式兜底；④ 原 `ApplyWin11Formats` 保留为兼容别名 |
| 「桌面事项清单」统一改名「待办事项」 | `DeskTodoForm.cs`、`AppCore.cs`（菜单项）、`ScheduleReminderForm.cs`（按钮「发送到待办事项」/「已发送到待办事项」、状态文字）、`ScheduleBridge.cs`、`TodoEditForm.cs`、`CalEvent.cs`（注释） | 全局替换文本；导出文件名前缀改为 `待办事项-时间.txt`；右键菜单项文本改「待办事项」 |
| 待办事项窗口可自由移动 + 靠边吸附 | `YunCal/DeskTodoForm.cs` | 按住标题栏/标题文字拖动（Cursor.Position 差值，避免旧实现相对坐标漂移）；松手 `EndDragAndSnap()`：距工作区边缘 ≤16px 自动吸附（左侧/右侧/顶部/底部各留 4px），否则原位；拖动仅在左键按下期间有效（`Control.MouseButtons` 校验 + 窗口失活复位），仍然「鼠标经过不吸附」 |
| 移除「双击空白处新建……」提示 | `YunCal/DeskTodoForm.cs` | 删除 `HintLabel` 控件与 `PlaceHint()`（连类一起删除） |
| 「日程」窗口 UI 优化 | `YunCal/SchedulePanel.cs` | 窗口 460×500；头部主标题 13pt 加粗/副标题灰色/关闭按钮 ✕ 右上；输入区白底淡灰描边卡片（时间 DateTimePicker + 全天 + 颜色下拉一行；内容框 + 添加按钮一行，按钮 96×42 与内容框等高）；1px 分隔线；列表标题行 + 右对齐计数；列表行 40px 高、时间列固定 84px、标题列自适应、行尾 ✕ 按钮 22×22、空状态「暂无日程，可在上方添加」 |
| 「关于」滚动区域过高、底部按钮被挡 | `YunCal/AboutForm.cs` | 窗口 560×600；`ScrollList` 高度 326→270；数据文件夹标签移到 (24,404)；「检查更新」按钮（原「检查最新版」改名）与「确定」按钮移到 y=556；底部三块（数据文件夹 / 检查更新+发布者 / 确定）全部完整可见 |
| 待办列表双击编辑恢复（双击变勾选的问题） | `YunCal/ToolsForm.cs` | ListView 开启 `FullRowSelect`/`HideSelection=false`；新增 `IsOnCheckBox(item, pt)` 用 `item.Bounds` 左列宽（约行高）判定是否在勾选框上：只有点在勾选框内才切换完成；`MouseDown` 在 `e.Clicks==1` 记录点击前 Done 与条目，`e.Clicks>=2 && 非勾选框` 时把第一下误切换还原后 `EditTodo(t)`；双击勾选框 = 两次切换（不弹编辑） |
| 关于「检查更新」404 后仍继续查 tags/仓库 | `YunCal/AboutForm.cs` | `UpdateChecker.CheckAsync` 第一步 `releases/latest` 404 时不再中断后续 tags/仓库探测（GitHub 仓库只有 tag 无 release 时不应报仓库不存在） |

实机验证：
- Win11 侧时钟仍显示两行自定义样式（未破坏）；Win7 侧改动逻辑为「不注入 DLL、改写系统格式」，同一路径在 Win11 已验证生效，Win7 经典 `TrayClockWClass` 与 Win11 调用同一套 GetTimeFormat 机制，待 Win7 实机回归确认。
- 待办事项窗口：悬停不动；按住标题栏可拖动；拖到右边缘（距边 ≤16px）自动吸附贴边；无提示条；标题「待办事项」；排序 高→中→低→无等级（无等级内最新在前）。
- 日程窗口截图：卡片/分隔线/列表层次清晰，无重叠裁切。
- 工具-待办：双击行内文字弹出「编辑待办」且不误改完成状态；点击勾选框可正常切换完成；点击勾选框双击不弹编辑。
- 关于窗口：版本 1.0.3、滚动区高度合适、「检查更新」按钮与「确定」按钮完整可见；点击「检查更新」本机因 GitHub API 不可达（127.0.0.1 劫持）提示失败，正常网络下会返回最新版本。

## 2026-12-25 第五轮改进（1.0.4 正式发布）

| 需求 | 改动文件 | 说明 |
| --- | --- | --- |
| Win7 时钟只显示天气云朵（文字未替换） | `YunCal/SysClock.cs` | Win7 经典任务栏 `TrayClockWClass` 走系统格式，但 `Apply` 在勾选「不注入」分支时仍叠加了一个「覆盖窗口」：它用 `SysWxIcon` 的**独立天气图标窗口**画在时钟右侧，文字由系统格式给出时该覆盖窗口只绘图标 → 出现「日期正常但旁边单独一朵云」的观感（如 01.PNG）。修复：① 经典任务栏不再创建覆盖窗口（`IsLegacyTray()` 时 `_cover=false` 且跳过 `Ensure/Publish`）；② 天气图标改为写进系统时间/日期格式的**文字段**（`ApplySystemFormats` 把 `{图标}` 位替换为内嵌的「☁」等 Emoji），由系统时钟自己画，不再有第二个窗口；③ `UpdateIcon` 在经典分支直接返回（不画独立图标窗）。 |
| 周数算法增加自定义开始日期 | `YunCal/Calc.cs`、`Life.cs`、`AppSettings.cs`、`SettingsForm.cs`、`SyncData.cs`、`HoverCard.cs` | ① `Calc.WeekNo(d, mode, customStart)` 新增 `mode=2`：以 `customStart` 为第 1 周第 1 天、每 7 天一周（跨年连续编号，开始日之前按 7 天回推 ≤0）；② `AppSettings.WeekNumStart`（yyyy-MM-dd）；③ 设置「周数和年进度」：周数算法下拉加第 3 项「自定义开始日期（该日为第 1 周的第 1 天）」，下方新增「开始日期」DateTimePicker（仅选第 3 项时可点）；④ `Life.WeekNo` 传 `ParseWeekStart`；`HoverCard` 无周信息兜底也走同一算法且关闭周数时不显示「第0周」；⑤ 同步数据加 `weekMode` 范围放宽到 2、新增 `weekStart` 字段。 |
| 计时器右列被输入内容压缩 | `YunCal/ToolsForm.cs` | 计时器页：`_tInfo`（「将在 15:40:34 结束 · 名称…」）由 `AutoSize=true` 改为固定 330px 宽 + `TextRenderer.MeasureText(WordBreak)` 重算高度实现自动换行；左侧计时器列 `MinimumSize=MaximumSize=346`（初始列宽固定），`TableLayoutPanel` 第 1 列 `Absolute 346`、第 2 列 `Percent 100`；右侧设置区 `Dock=Fill`，窗口再窄也不会挤压右列。 |
| 关于窗口底部一大块空白 | `YunCal/AboutForm.cs` | 窗口高 600→506：滚动区 270、数据文件夹 404、「检查更新」与「确定」按钮 y=466、发布者标签 472；实测截图空白消除、按钮完整可见。 |
| 版本号与 GitHub 发行 | `Properties/AssemblyInfo.cs`、`README.md` | 版本 1.0.3→**1.0.4**（AssemblyVersion/FileVersion/InformationalVersion）；根目录新增仓库 `README.md`（功能介绍、系统要求、运行、数据目录、版本记录）；提交并推送 `main`、打标签 `v1.0.4`、创建 GitHub Release 并上传 `任我行日历win10.exe`。 |

## 2026-12-25 第六轮改进（1.0.5 发布）

| 需求 | 改动文件 | 说明 |
| --- | --- | --- |
| 倒计时选项卡按参考图完整显示 | `YunCal/ToolsForm.cs` | 整页重写为「计时器(上) / 目标日倒计时列表(中) / 编辑表单(下)」三段：`timerBox`/`listBox`/`bottom(edit)` 手动坐标摆放（AutoScroll 下不用 Dock 混排）；`FlowWrap` 逐控件流式排布（放不下才换行，长文本整行 WordBreak 自动换行）；「最后 N 秒嘀声倒数」独立一行不拆散；快捷按钮按文字实测宽度排；复选框宽度 AutoSize 实测避免被截 |
| Win7 时钟替换仍不完整 | `YunCal/SysClock.cs`、`YunCal/TaskbarClock.cs` | 理由：系统格式只能渲染「两行普通文字」，Win7 的 `TrayClockWClass` 在仅写 `sShortTime/sShortDate` 时会把自定义文本拆得面目全非（用户见「只剩云」）。改为：Win7 经典任务栏一律用**覆盖窗（`YunCalClock`，TOPUP 无激活窗口）**在 系统时钟上方 自绘完整样式（与龙日历 3.2 一致），`Apply` 跳过系统格式写入并还原旧残留，`UpdateIcon` 在经典任务栏隐藏独立图标窗；不注入 explorer（关机不崩） |
| 「检查更新」提示「仓库尚未创建或暂无发布」 | `YunCal/AboutForm.cs` | ① 原因是仓库被设为 private → 匿名 API 一律 404（GitHub 对私有仓不暴露存在性）；已将仓库设为 public。② 请求改用 `SocketsHttpHandler{UseProxy=false}` 直连（不受系统代理/WinHTTP 干扰）；③ 只有 GitHub 明确返回 `Not Found` 才提示「未发布」，其他 404/超时按网络错误提示；④ API 不通时退回抓 releases 页面 HTML 的 tag；⑤ 错误提示更具体（超时/代理/解析失败） |
| 版本号与发行 | `Properties/AssemblyInfo.cs` | 1.0.4 → **1.0.5**（AssemblyVersion/FileVersion 1.0.5.0、InformationalVersion 1.0.5）；推送 main、标签 v1.0.5、GitHub Release 并上传 exe |

## 2026-12-25 第七轮修复（1.0.6：日程提醒「语音播完后循环提示音」不生效）

**现象**：定时日程到点 → 右下角「日程提醒」弹窗出现 → 语音播完后，若用户不做任何操作，本应持续循环播放提示音，但实际听不到循环。

**排查到的根因（多处叠加）**：
1. **通道冲突（主因）**：循环提示音用 `SystemSounds.Asterisk.Play()`（winmm PlaySound 通道），而 `Chime.Finish()` 在每次释放播放资源时会调用 `PlaySound(IntPtr.Zero, IntPtr.Zero, 0)` 停掉当前系统声音 —— 语音刚播完那一瞬间正好把循环提示音一并掐断。
2. **门控被长期挂起**：`ArmLoopBeep()` 用 `Chime.Busy || SoundQueue.Busy` 判断「语音是否播完」，而 `Chime.Busy` 在 `ChimePending>0`（整点报时排队）、`_sapiBusy>0`、`LiveBgm`（背景音乐）忙时都返回 true —— 这些状态可能长期挂着（例如在线 EdgeTTS 失败后走离线 SAPI、LiveBusy 未清），循环就一直被门控拦住。
3. **启动顺序竞态**：`AppCore` 里 `ShowFor()` 先弹窗（立即 `ArmLoopBeep`）、后 `SpeakReminder()` 才把语音入队，门控首次判定时语音还没排进队列，循环抢在语音前响一声/或误判已完成。
4. **重复启动**：`ScheduleReminderForm` 构造与 `Shown` 各调一次 `Rebuild()`，`ArmLoopBeep` 被触发两次，循环线程被重复创建/覆盖。
5. **用户操作后被 Rebuild 重新武装**：点「稍后/完成/发送」→ `StopLoopBeep()` → `BeginInvoke(Rebuild)` → 又 `ArmLoopBeep()`，循环被重新启动（越点越响）。

**修复**：
- `Chime.cs`：循环提示音改为**自合成 WAV（两声短促「叮叮」≈0.39s）+ 独立 `WaveOutEvent`** 在专属后台线程播放；完全不经过 `Chime._cur` / `PlaySound` / `SystemSounds`，既不会被 `Chime.Finish` 掐断，也不打断正在进行的语音/报时/闹钟/秒嘀声。`StartLoopBeep` 加幂等（已在跑则不重启）；`StopLoopBeep` → `StopLoopThread` 拆开，启动时不再清 `_loopGate`。
- `Chime.cs`：新增 `VoiceBusyNow`（正在播语音音频 `Kind.Queue`）、`SpeechBusyNow`（SAPI 同步朗读 `_syncSapi>0`）。
- `ScheduleReminderForm.cs`：新增 `VoiceStillPlaying()`（只查 `SoundQueue.Busy || Chime.VoiceBusyNow || Chime.SpeechBusyNow`，不再用 `Chime.Busy`）；新增 `_loopSuppressed`：用户点任意按钮（稍后/完成/发送/关闭/全部）后本次弹窗不再自动重启循环，直到下一次新弹窗（`ShowFor` 新建窗口）才恢复；`ShowFor` 合并到新日程时解除抑制。
- `AppCore.cs`：三处 `ShowFor` 与 `SpeakReminder` 的调用顺序改为**先语音后弹窗**（ICS 到点 / 普通日程到点 / 稍后重弹），并在稍后重弹时也补一句语音。
- 诊断日志：`error.log` 会记录「提醒循环提示音：线程已启动」「第 N 次发声」（可据此确认循环在工作）。

**实机验证（Win11 1920×1080）**：植入 40 秒后到点的日程 → 到点弹窗 → 语音播完（离线路径约 9 秒）后循环开始：日志依次出现 `第 1 次发声`(17:55:25) → `第 2 次`(17:55:27) → `第 3 次` → `第 10 次`(17:55:44) → `第 20 次`(17:56:04)，每约 2 秒一次；点「确认完成」窗口关闭后不再有新的发声记录（循环停止）。测试日程已清理、用户数据已还原。

**影响范围**：`Chime.cs`（循环提示音实现）、`ScheduleReminderForm.cs`（ArmLoop 门控与抑制）、`AppCore.cs`（3 处调用顺序）。其它提示音（到点语音 `SoundQueue.Speak`、报警提示 `SoundQueue.Beep(SystemSounds.Exclamation)`、倒计时结束音 `AlarmService.PlayCountdownSound`、计时器秒嘀声 `Chime.PlayWav`、整点报时 `Chime.PlayTime`、闹钟 `AlarmRingForm`）均未改其播放通道，且与新的循环提示音（独立 WaveOut）互不阻塞、互不打断。

## 2026-12-28 2.1.0（三版本统一发行）

与兼容版 `任我行日历.exe`、Win7 专用版统一为 **2.1.0**；GitHub `rwxpc/RWX-Calendar` 已发布 `v2.1.0`（三个 exe 资产）。

- 设置 → **任务栏时钟** 新增「周数和年进度」区块（原「生活助手」）；周数算法、自定义开始日期、显示项与配置键不变。因加载/保存回调在 `BuildFeatures4` 而页面构建在构造函数，相关控件提升为 `SettingsForm` 类字段。
- 时钟样式：移除「农历日」字段；第一行与第二行都含星期时仅保留第一行（`Fmt.DedupeWeekday` 在加载旧配置与保存自定义格式时自动去重）；`{周数}` 与本页「周数」勾选同步。
- 倒计时：长文本按像素断行并支持悬停完整预览（新增 `YunCal/TextWrap.cs`）。
- 语音：报时/天气/日程/闹钟/提醒统一 Windows 中文 SAPI（zh-CN），不再依赖在线 EdgeTTS 与内置录音；数字时间自动转中文朗读。
- 日程对话框新增「提醒（可选）」。
- 构建：`-p:Win7Edition=true` 会编译出 `任我行日历-Win7版.exe`（编译期禁注入），默认配置为 Win10/11 版。

> 兼容版（net48 工程 `任我行日历2.0.1-源码/`）另有 UNC 网络路径下点击「设置」无响应的修复（`YunCal/Environment.cs` 的安全图标获取），本工程为 .NET 8，不涉及。

**修复补丁**：主菜单「日程面板」改名「日程」；日程对话框移除与标题栏重复的内容区关闭按钮；`SchedulePanel.ShowOnce` 增加异常兜底与窗口复用状态修复（本工程图标每次独立创建，不存在兼容版的共享图标释放问题）。

界面实拍截图见仓库根目录 [`docs/screenshots/`](../docs/screenshots/README.md)，根目录 `README.md` 的「界面预览」章节已引用（Win10/11 版与兼容版界面一致）。

## 2026-12-29 2.1.1（提醒新增法定工作日 / 日程窗口统一入口 / 顶部布局修复）

- **提醒新增「法定工作日」**：`EventEditForm` 新增特殊标记 `WorkdayOnly = -3`，`ChoiceText(-3)` =「法定工作日」，`IsWorkdayOnly(list)` 供调度判断；日程窗口「提醒（可选）」菜单（`SchedulePanel`）与「编辑日程」提醒多选列表（`EventEditForm`）都提供该项。仅勾选它时按「法定工作日到点提醒」处理（`AppCore.Offsets` 返回 `{0}`），与提前量同选则叠加；`CheckReminders` 与 `CheckDueWindowReminders` 用 `Life.IsWorkday(date)` 门控——只在法定工作日（含调休上班）提醒，周末与法定节假日不提醒。数据仍存 `CalEvent.Reminders` 整数列表（如 `[-3]` 或 `[-3,0]`），旧版本读到会忽略负数（`Offsets` 只取 `0..44640`），向后兼容。
- **日程窗口顶部不再重叠**：颜色下拉宽度 78→56，`SchedulePanel` 新增 `OnLoad` / `OnDpiChanged` → `LayoutTopRow()`，按当前 DPI 实测「全天」复选框宽度后依次排列：时间 → 全天 → 提醒（可选，占满剩余宽度）→ 颜色（靠右），高 DPI 下也不会压住「全天」。
- **日历左下角「日程」入口统一**：`CalendarPanel` 左下角「日程」标签与日期格双击改为 `HidePanel()` + `SchedulePanel.ShowOnce(S, 选中日期)`，不再展开旧的内嵌日程页；与右键「设置日程 / 查看当日日程」、主菜单「日程」打开同一个窗口，功能、UI 完全一致。
- **版本**：三版本（兼容版 / Win10_11 版 / Win7 版）统一 **2.1.1** 并全部发行；`docs/screenshots/06-schedule-dialog.png` 为 2.1.1 日程对话框截图。
- **实机验证（Win11 1920×1080）**：日程窗口顶部「全天」完整可见、提醒按钮与颜色框间距正常；提醒菜单出现「法定工作日」，单独选中后按钮文字变为「法定工作日」，添加后 `events.json` 记录 `Reminders:[-3]`，到点正常弹出「日程提醒」窗口；「编辑日程」提醒列表出现「法定工作日」，勾选保存得 `[-3,0]`，重开回显已勾选；点击日历面板左下角「日程」与日期双击均打开同一个「日程」窗口。兼容版与 Win7 版同样实测通过。

## 2026-12-29 2.2.0（Apple 设计风格全量 UI 改造）

- **设计系统**：新增 `YunCal/UiTheme.cs`（浅/深语义色令牌 + Windows 系统主题监听）、`UiPaint.cs`（圆角/渐变/阴影/线性图标/按钮状态）、`UiMenuRenderer.cs`（浮层菜单）；重写 `Theme.cs` 兼容旧字段；`Program.cs` 先 `SetUnhandledExceptionMode` 再 `UiTheme.Start()` 并注册全局菜单渲染器。
- **日历头部与浮层**：`CalendarPanel.cs` 改为柔和天空蓝渐变 + 深色语义文字、天气卡片、今日实心蓝胶囊、底部分段控件；`HoverCard.cs` 圆角高光边与 Regular 材质，尊重系统「减少透明度」。
- **设置侧边栏**：新增 `UiSidebar.cs`，`SettingsForm.cs` 的 9 个顶部标签改为左侧固定侧边栏，无原生标签头残留，9 个分页名称、顺序与配置键不变。
- **工具下划线标签栏**：新增 `UiUnderlineTabControl.cs`，`ToolsForm.cs` 顶部自绘下划线标签 + 2px 蓝色指示；原生 `TabControl` 标签条压缩并遮罩，页面由原生 `TabControl` 承载，保留倒计时页等原有布局与 AutoScroll 行为。
- **日程/提醒/待办/关于**：`SchedulePanel.cs`、`ScheduleReminderForm.cs`、`DeskTodoForm.cs`、`EventEditForm.cs`、`AboutForm.cs` 接入 `IThemeAware` 与 `UiPaint.StyleButton`；修复 `FlatAppearance.BorderColor` 不接受 `Color.Transparent` 导致待办窗口打不开的异常。
- **深色模式**：跟随 Windows 系统主题自动切换（`WM_SETTINGCHANGE` / `WM_THEMECHANGED`），所有已打开窗口即时刷新，输入控件底色同步。
- **版本与截图**：三版本统一 **2.2.0** 并全部发行；根目录 `docs/screenshots/` 更新为 7 张 2.2.0 实拍截图（含深色模式）。

## 2026-12-31 2.2.1（日历头部天气部分还原）

- `YunCal/CalendarPanel.cs`：`PaintLeft` 天气区域还原为 2.1.1 样式与逻辑 —— 恢复 `_sceneOn = S.PanelScene && Weather.Ok;`、原样绘制 `WxScene`（移除渐变罩）、场景态白字/白喇叭与半透明深色天气卡片（圆角 8px、无高光描边）、旧齿轮与「退出」无底色及文字阴影；场景动画刷新、文字阴影与分隔线透明度等关联逻辑同步恢复。
- 其余 2.2.0 改造不变（非场景态柔和天空蓝渐变头部、今日蓝胶囊、底部分段控件、设置侧边栏、工具下划线标签栏、跟随系统深浅色）。
- 三版本统一 **2.2.1** 并全部发行；`docs/screenshots/01-calendar-panel.png` 更新为还原后的天气动态场景实拍。
