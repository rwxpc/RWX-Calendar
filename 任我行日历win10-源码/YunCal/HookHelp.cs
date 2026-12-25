using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace YunCal;

public static class HookHelp
{
	public static SynchronizationContext Ui;

	private static bool _shown;

	public static bool LooksBlocked(string err)
	{
		if (!string.IsNullOrEmpty(err))
		{
			if (!err.Contains("安全软件") && !err.Contains("释放钩子组件失败") && !err.Contains("缺少钩子组件"))
			{
				return err.Contains("无法访问资源管理器");
			}
			return true;
		}
		return false;
	}

	public static void Report(AppSettings s, string err)
	{
		if (_shown || s == null || !s.HookWarn || !LooksBlocked(err) || Ui == null)
		{
			return;
		}
		_shown = true;
		Ui.Post((object? _) =>
		{
			try
			{
				ReminderToast reminderToast = new ReminderToast("⚠ 任务栏时钟自定义样式没有生效", "可能被安全软件拦截了", null, Color.Empty);
				reminderToast.AddButton("怎么解决", Show);
				reminderToast.Show();
			}
			catch (Exception ex)
			{
				Paths.Log("HookHelp " + ex.Message);
			}
		}, null);
	}

	public static string Text(string err)
	{
		return "任我行日历通过一个小组件（钩子）修改 Windows 任务栏时钟的显示格式。360、火绒、腾讯电脑管家等安全软件有时会把它当成可疑行为拦截。\r\n\r\n" + (string.IsNullOrEmpty(err) ? "" : ("当前状态：" + err + "\r\n\r\n")) + "解决办法（任选其一）：\r\n1. 把下面两个位置加入安全软件的信任区 / 白名单：\r\n   · 程序：" + Environment.ProcessPath + "\r\n   · 钩子组件所在文件夹：" + Paths.DefaultDir + "\r\n   火绒：安全工具 → 信任区 → 添加文件/文件夹；360：木马查杀 → 信任区 → 添加；\r\n   腾讯电脑管家：病毒查杀 → 信任区；Windows 安全中心：病毒和威胁防护 → 管理设置 → 排除项 → 添加排除项。\r\n2. 如果安全软件的“隔离区 / 恢复区”里有 longrl*.dll，把它恢复并信任。\r\n3. 加好后右键任务栏时间 → 重启资源管理器，或者重新打开任我行日历。\r\n4. 不想加白名单：在设置 → 任务栏时钟里打开“系统时钟显示不了自定义内容时自动改为覆盖显示”，任我行日历会改为把时间画在系统时钟上方，不需要钩子。\r\n\r\n任我行日历免费、无广告、不联网上传数据；钩子只修改任务栏时钟的文字格式，退出任我行日历时自动还原。";
	}

	public static void Show()
	{
		using Form form = new Form
		{
			Text = "任我行日历：任务栏时钟被拦截怎么办",
			StartPosition = FormStartPosition.CenterScreen,
			AutoScaleMode = AutoScaleMode.Dpi,
			Font = new Font(UiFont.Name, 9.5f),
			ClientSize = new Size(620, 420),
			MinimizeBox = false,
			TopMost = true
		};
		TextBox box = new TextBox
		{
			Multiline = true,
			ReadOnly = true,
			Dock = DockStyle.Fill,
			ScrollBars = ScrollBars.Vertical,
			Text = Text(ClockHook.LastError),
			BackColor = SystemColors.Window
		};
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			FlowDirection = FlowDirection.RightToLeft,
			Padding = new Padding(6)
		};
		Button button = new Button
		{
			Text = "关闭",
			AutoSize = true,
			DialogResult = DialogResult.OK
		};
		Button button2 = new Button
		{
			Text = "打开钩子文件夹",
			AutoSize = true
		};
		Button button3 = new Button
		{
			Text = "复制两个路径",
			AutoSize = true
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			try
			{
				Process.Start("explorer.exe", "\"" + Paths.DefaultDir + "\"")?.Dispose();
			}
			catch
			{
			}
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			try
			{
				Clipboard.SetText(Environment.ProcessPath + "\r\n" + Paths.DefaultDir);
			}
			catch
			{
			}
		};
		flowLayoutPanel.Controls.AddRange(new Control[3] { button, button2, button3 });
		form.Controls.Add(box);
		form.Controls.Add(flowLayoutPanel);
		form.AcceptButton = button;
		form.Shown += (object? _, EventArgs _) =>
		{
			box.Select(0, 0);
		};
		form.ShowDialog();
	}
}
