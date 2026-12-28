# 任我行日历 2.1.0 兼容版（源码工程）

基于「龙日历」Win7 精简版（v6.8.7，.NET Framework 4.8 WinForms）反编译工程重构，
保留原时钟接管代码（longrl32/64.dll + `Local\YunCalClockFmt_v1`），
并融合「多功能日历」的**日程**与**待办事项**功能，生成 `任我行日历.exe`（兼容版，Win7 ~ Win11）。

## 构建

- 可执行文件名：`任我行日历.exe`（工程 `AssemblyName=任我行日历`，版本 2.1.0）。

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
| `Properties/AssemblyInfo.cs` | 产品/公司/版权/版本：任我行日历 2.1.0，任我行电脑工作室 |
| `ModuleInit.cs` | 补回 ilspy 反编译丢失的 `<Module>` 静态构造函数（Costura 挂载） |

## 数据兼容

- 沿用龙日历的 `events.json` / `todos.json` 结构；`TodoItem` 新增字段有默认值，旧数据可直接读。
- 首次启动若检测到旧版多功能日历的 `%APPDATA%\electron-calendar\events.json` / `todos.json`，
  会按标题+日期+时间去重导入一次（`.legacy-imported` 标记，不覆盖已有数据）。

## 界面预览

2.1.0 实拍截图见仓库根目录 [`docs/screenshots/`](../docs/screenshots/README.md)，根目录 `README.md` 的「界面预览」章节已引用（三个版本界面一致）。

## 许可与来源说明

- 本工程为内部重构产物，基于本机 `龙日历.exe`（v6.8.7）的反编译结果。
- 原程序内嵌资源（图标/语音/节假日数据等）保持原样随包。
