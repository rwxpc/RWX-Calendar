# 任我行日历 2.2.1 兼容版（源码工程）

基于「龙日历」Win7 精简版（v6.8.7，.NET Framework 4.8 WinForms）反编译工程重构，
保留原时钟接管代码（longrl32/64.dll + `Local\YunCalClockFmt_v1`），
并融合「多功能日历」的**日程**与**待办事项**功能，生成 `任我行日历.exe`（兼容版，Win7 ~ Win11）。

## 构建

- 可执行文件名：`任我行日历.exe`（工程 `AssemblyName=任我行日历`，版本 2.2.1）。

```bash
dotnet build 任我行日历.csproj -c Release
# 产物: bin/Release/net48/任我行日历.exe
```

- 依赖：.NET Framework 4.8 开发包、`dotnet` SDK 8+；`libs/` 内已备齐 NAudio / System.Text.Json 等依赖 DLL。
- 单文件：Costura 把全部依赖压缩进 exe（`costura.*.compressed`），
  `ModuleInit.cs` 中的 `[ModuleInitializer]` 负责在启动时挂载 `Costura.AssemblyLoader.Attach()`；
  无需随附 DLL 即可运行（只需 exe + exe.config）。
- 图标：`app.ico` 来自 `Calendar.ico`（源码仓 `docs/` 同级目录）；关于对话框的图标取自程序自身。

## 与「多功能日历」融合的改动（新增/修改文件）

| 文件 | 内容 |
| --- | --- |
| `YunCal/UnifiedStore.cs` | 融合数据层：日程 ↔ 桌面事项双向关联、统一视图（ForDay）、发送到事项清单、旧数据导入 |
| `YunCal/UnifiedListForm.cs` | 桌面事项清单（融合窗口）：全部/今天/未来7天/已完成过滤，类型徽标、截止/重复列，勾选完成、转换、编辑、删除 |
| `YunCal/TodoEditForm.cs` | 事项编辑对话框（标题/备注/截止/优先级/重要） |
| `YunCal/TodoItem.cs` | 新增 `EventId`（关联日程）与 `Source`（event/todo/legacy）字段 |
| `YunCal/CalendarPanel.cs` | 日程右键菜单（编辑 / 发送到桌面事项清单 / 在事项清单中查看 / 删除） |
| `YunCal/AppCore.cs` | 右键菜单「桌面事项清单（日程融合）」入口；`DoAction` / `OnHotkey` 的 `unified` 分支；启动时一次性从旧版 `electron-calendar` 导入数据（`.legacy-imported` 标记） |
| `YunCal/Paths.cs` | 数据目录改为 `%APPDATA%\RWXCalendar`（与龙日历 `Longrili` 隔离） |
| `YunCal/Program.cs` / `AppCore.cs` / `ClockHook.cs` | 单实例互斥体/事件/共享内存改名为 `RWXCalendar_*`，避免与本机已装的龙日历互斥冲突 |
| `Properties/AssemblyInfo.cs` | 产品/公司/版权/版本：任我行日历 2.2.1，任我行电脑工作室 |
| `ModuleInit.cs` | 补回 ilspy 反编译丢失的 `<Module>` 静态构造函数（Costura 挂载） |

## 数据兼容

- 沿用龙日历的 `events.json` / `todos.json` 结构；`TodoItem` 新增字段有默认值，旧数据可直接读。
- 首次启动若检测到旧版多功能日历的 `%APPDATA%\electron-calendar\events.json` / `todos.json`，
  会按标题+日期+时间去重导入一次（`.legacy-imported` 标记，不覆盖已有数据）。

## 2.2.1 变更（日历头部天气部分还原）

- `YunCal/CalendarPanel.cs` 的 `PaintLeft` 天气区域还原为修改前（2.1.1）样式与逻辑：恢复 `_sceneOn = S.PanelScene && Weather.Ok;`、原样绘制 `WxScene`（去掉渐变罩）、场景态白字/白喇叭与半透明深色天气卡片（圆角 8px、无高光描边）、旧齿轮与「退出」无底色及文字阴影；场景动画刷新区域、文字阴影、分隔线透明度等相关逻辑一并恢复。
- 其余 2.2.0 改造不变：非场景态柔和天空蓝渐变头部、今日蓝色胶囊、底部分段控件、设置侧边栏、工具下划线标签栏、跟随系统深浅色。
- 三版本统一 **2.2.1**；`docs/screenshots/01-calendar-panel.png` 更新为还原后的天气动态场景实拍。

## 2.2.0 变更（Apple 设计风格全量 UI 改造）

| 需求 | 改动文件 | 说明 |
| --- | --- | --- |
| 设计系统核心 | 新增 `YunCal/UiTheme.cs`、`UiPaint.cs`、`UiMenuRenderer.cs`；重写 `YunCal/Theme.cs` | Apple HIG 语义色令牌（浅/深双板）、圆角/渐变/阴影/线性图标原语、浮层菜单渲染器；`UiTheme.Start()` 监听 `WM_SETTINGCHANGE` / `WM_THEMECHANGED` 自动跟随 Windows 系统主题；`IThemeAware` 统一窗口刷新，`ApplyInputs` 同步输入控件底色。 |
| 设置窗口侧边栏 | 新增 `YunCal/UiSidebar.cs`；改 `YunCal/SettingsForm.cs` | 9 个顶部标签改为左侧固定侧边栏（线性图标 + 蓝色胶囊选中态），无原生标签头残留；9 个分页名称、顺序与配置键不变。 |
| 工具窗口下划线标签栏 | 新增 `YunCal/UiUnderlineTabControl.cs`；改 `YunCal/ToolsForm.cs` | 顶部自绘下划线标签栏 + 2px 蓝色指示；原生 `TabControl` 标签条压缩并遮罩，页面由原生 `TabControl` 承载，保留倒计时页等原有布局与 AutoScroll 行为。 |
| 日历主面板与浮层 | `YunCal/CalendarPanel.cs`、`HoverCard.cs` | 柔和天空蓝渐变头部 + 深色语义文字、天气卡片、今日实心蓝胶囊、底部分段控件；悬停卡片圆角高光边与Regular材质。 |
| 日程/提醒/待办/关于 | `YunCal/SchedulePanel.cs`、`ScheduleReminderForm.cs`、`DeskTodoForm.cs`、`EventEditForm.cs`、`AboutForm.cs`、`Program.cs` | 接入 `IThemeAware` 与 `UiPaint.StyleButton`；圆角输入卡片、语义色与按钮主次层级；修复 `FlatAppearance.BorderColor` 不接受 `Transparent` 导致的待办窗口异常；`Program.cs` 初始化顺序调整（先 `SetUnhandledExceptionMode` 再 `UiTheme.Start()`）。 |
| 版本与截图 | `Properties/AssemblyInfo.cs`、根目录 `README.md`、`docs/screenshots/` | 2.1.1 → **2.2.0**；7 张 2.2.0 实拍截图替换旧图并新增深色模式截图。 |

## 2.1.1 变更（2026-12-29）

| 需求 | 改动文件 | 说明 |
| --- | --- | --- |
| 日程「提醒」新增「法定工作日」 | `YunCal/EventEditForm.cs`、`YunCal/SchedulePanel.cs`、`YunCal/AppCore.cs` | `EventEditForm.WorkdayOnly = -3` 作为提醒列表特殊标记（`ChoiceText(-3)` =「法定工作日」）；日程窗口提醒菜单与「编辑日程」提醒多选列表都提供该选项。只勾它时按「法定工作日到点提醒」处理（`Offsets` 返回 `{0}`），与提前量同选则叠加；`CheckReminders` / `CheckDueWindowReminders` 用 `Life.IsWorkday`（含调休上班、周末与法定节假日不算）做门控。 |
| 提醒框不再压住「全天」 | `YunCal/SchedulePanel.cs` | 颜色下拉宽度 78→56；`OnLoad` / `OnDpiChanged` 调用 `LayoutTopRow()` 按实际 DPI 动态排版：时间 → 全天 → 提醒（占满中间剩余宽度）→ 颜色（靠右）。 |
| 日历左下角「日程」入口统一 | `YunCal/CalendarPanel.cs` | 左下角「日程」标签与日期格双击不再展开旧的内嵌日程页，而是 `HidePanel()` 后调用 `SchedulePanel.ShowOnce(S, 选中的日期)`，与右键「设置日程 / 查看当日日程」、主菜单「日程」共用同一个窗口。 |

## 界面预览

2.2.1 实拍截图见仓库根目录 [`docs/screenshots/`](../docs/screenshots/README.md)，根目录 `README.md` 的「界面预览」章节已引用（三个版本界面一致）。

## 许可与来源说明

- 本工程为内部重构产物，基于本机 `龙日历.exe`（v6.8.7）的反编译结果。
- 原程序内嵌资源（图标/语音/节假日数据等）保持原样随包。
