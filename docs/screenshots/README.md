# 界面截图清单

2.2.0 兼容版（`任我行日历.exe`，Apple 设计风格全量改造）在 Windows 11 下的实拍截图，供根目录 `README.md` 的「界面预览」章节引用。

根目录 README 使用相对路径引用本目录图片，例如：

```markdown
![日历主面板](docs/screenshots/01-calendar-panel.png)
```

| 文件 | 内容 | 尺寸 | 大小 | SHA256 |
|---|---|---|---|---|
| `01-calendar-panel.png` | 日历主面板（柔和天空蓝渐变头部、天气卡片、今日蓝胶囊、底部分段控件） | 468×650 | 172,297 B | `fd6edab0990fd57b8fceb8016f4bd7dae25710064e3e181a39d981ba6caa505e` |
| `02-schedule-reminder.png` | 日程提醒弹窗（语义色卡片、主次按钮层级） | 470×380 | 10,981 B | `a0a9a8bb3d0f81a9fb1821e8be00dd0a99da0008168191c71b8c276eb7077919` |
| `03-todo-window.png` | 待办事项窗口（蓝色标题、置顶激活态按钮） | 320×400 | 2,982 B | `578a85f5bea5d5281448f17070d7b6b9d524a39382a3abe64c5925853dcf25a7` |
| `04-settings-taskbar-clock.png` | 设置 → 左侧固定侧边栏（任务栏时钟页） | 730×810 | 139,414 B | `ae15f035c3e7b9bdc3413c994c6bd60139547586a62172ead91cf0ba4894d875` |
| `05-tools-countdown.png` | 工具 → 顶部下划线标签栏、计时器与倒计时 | 876×719 | 93,991 B | `8d4baf3e7405e6906931727db6dc11c3c9f42716081cc551bf3e30b92759104d` |
| `06-schedule-dialog.png` | 日程对话框（圆角输入卡片、提醒可选含法定工作日） | 490×550 | 30,670 B | `f16aadd65fe58f5690c45dbefb0a759541062faa8628dce611077b5c0a089e11` |
| `07-dark-mode.png` | 深色模式（跟随 Windows 系统主题自动切换） | 400×600 | 86,287 B | `a4ba4fdec1654a3723d842f0f9c8306f741eb328e0f75231d1898dbab978cd85` |

合计约 536 KB。截图仅用于功能展示，不含个人信息与密钥；原始全屏截屏位于本机 `_work/`，未纳入仓库。

## 更新截图

覆盖同名文件后重新计算校验值并同步更新本表与根目录 README 的说明文字：

```bash
cd 任我行日历项目根目录
cp <新截图> docs/screenshots/01-calendar-panel.png
sha256sum docs/screenshots/*.png
git add docs/screenshots/ README.md
git commit -m "docs: 更新界面预览截图"
git push origin main
```
