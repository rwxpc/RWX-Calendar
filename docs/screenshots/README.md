# 界面截图清单

2.1.1 兼容版（`任我行日历.exe`）在 Windows 11 下的实拍截图，供根目录 `README.md` 的「界面预览」章节引用（01~05 为 2.1.0 同界面截图，06 为 2.1.1 新增）。

根目录 README 使用相对路径引用本目录图片，例如：

```markdown
![日历主面板](docs/screenshots/01-calendar-panel.png)
```

| 文件 | 内容 | 原始截图 | 尺寸 | 大小 | SHA256 |
|---|---|---|---|---|---|
| `01-calendar-panel.png` | 日历主面板（天气、农历月历、日程入口） | `Tools3000_20261228_141016_456.png` | 393×636 | 69,343 B | `155a7792c447b2f210ae194be8bdbb038fb4d5e0552c18bb07882cbd17c5682a` |
| `02-schedule-reminder.png` | 日程提醒弹窗 | `Tools3000_20261228_140834_797.png` | 470×380 | 17,585 B | `18daf8842f1139476920009b63b4e372a67f73d8589cec94b7bb1ec7b9eb999b` |
| `03-todo-window.png` | 待办事项窗口 | `Tools3000_20261228_140854_692.png` | 320×400 | 8,920 B | `e6228e1556f629d8f3e02205014db9c44439f9eba278f8a43d358c541b4a90e2` |
| `04-settings-taskbar-clock.png` | 设置 → 任务栏时钟（9 种时钟样式） | `Tools3000_20261228_140918_451.png` | 702×792 | 114,887 B | `97a25b24ce50ee276107c7a7bab979496bc1b3a5d24ffffadb7ea73091467084` |
| `05-tools-countdown.png` | 工具 → 计时器与目标日倒计时 | `Tools3000_20261228_141100_218.png` | 862×712 | 90,716 B | `7103197af9090b0ba6fe34954246551f5a31f8e8bc0cea1a514064e3045a7a43` |
| `06-schedule-dialog.png` | 日程对话框（2.1.1：提醒选项含法定工作日、颜色框压缩不再遮挡「全天」） | 2026-12-29 实机截屏裁剪 | 476×539 | 44,865 B | `15b8e766f205bd4e71424a6c82699a02ed36ef66d58fc90313f36b8270e7d9d7` |

合计约 347 KB。截图仅用于功能展示，不含个人信息与密钥；原始文件位于本机 `C:\Users\Admin\AppData\Local\Tools3000\Screenshots\`，未纳入仓库。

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
