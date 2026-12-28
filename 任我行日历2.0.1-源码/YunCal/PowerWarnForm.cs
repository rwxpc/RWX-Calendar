using System;
using System.Drawing;
using System.Windows.Forms;

namespace YunCal;

public sealed class PowerWarnForm : Form
{
	private readonly Timer _t = new Timer
	{
		Interval = 500
	};

	public PowerWarnForm(AppSettings s, DateTime at, string act)
	{
		PowerWarnForm powerWarnForm = this;
		Text = "任我行日历 定时" + act;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = (MinimizeBox = false);
		TopMost = true;
		ShowInTaskbar = true;
		StartPosition = FormStartPosition.CenterScreen;
		AutoScaleMode = AutoScaleMode.Dpi;
		Font = new Font(UiFont.Name, 10.5f);
		ClientSize = new Size(380, 120);
		Label l = new Label
		{
			Bounds = new Rectangle(14, 14, 352, 50),
			Font = new Font(UiFont.Name, 12f)
		};
		Button button = new Button
		{
			Text = "立即" + act,
			Bounds = new Rectangle(150, 76, 100, 30)
		};
		Button button2 = new Button
		{
			Text = "取消",
			Bounds = new Rectangle(262, 76, 100, 30)
		};
		Controls.AddRange(new Control[3] { l, button, button2 });
		CancelButton = button2;
		FontOwner.Track(this);
		_t.Tick += (object? _, EventArgs _) =>
		{
			TimeSpan timeSpan = at - DateTime.Now;
			if (timeSpan <= TimeSpan.Zero)
			{
				Go();
			}
			else
			{
				l.Text = $"电脑将在 {Math.Ceiling(timeSpan.TotalSeconds):0} 秒后{act}。\n请先保存正在编辑的文件。";
			}
		};
		button.Click += (object? _, EventArgs _) =>
		{
			Go();
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			powerWarnForm._t.Stop();
			if (!s.PowerDaily)
			{
				s.PowerOn = false;
				s.Save();
			}
			powerWarnForm.Close();
		};
		Shown += (object? _, EventArgs _) =>
		{
			powerWarnForm._t.Start();
			powerWarnForm.Activate();
		};
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			powerWarnForm._t.Dispose();
		};
		void Go()
		{
			powerWarnForm._t.Stop();
			powerWarnForm.Close();
			if (!s.PowerDaily)
			{
				s.PowerOn = false;
				s.Save();
			}
			Power.Do(s.PowerAction);
		}
	}
}
