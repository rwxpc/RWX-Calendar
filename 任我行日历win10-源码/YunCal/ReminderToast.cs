using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Media;
using System.Windows.Forms;

namespace YunCal;

public sealed class ReminderToast : Form
{
	private static readonly List<ReminderToast> Open = new List<ReminderToast>();

	protected override bool ShowWithoutActivation => true;

	public new void Show()
	{
		if (Quiet.Active)
		{
			if (!Quiet.Defer(() =>
			{
				if (!IsDisposed)
				{
					base.Show();
				}
			}))
			{
				Dispose();
			}
		}
		else
		{
			base.Show();
		}
	}

	public ReminderToast(CalEvent ev)
		: this("⏰ 日程提醒", (string.IsNullOrEmpty(ev.Time) ? "" : (ev.Time + "  ")) + ev.Title, null, Color.Empty)
	{
	}

	public ReminderToast(string header, string text, string url, Color accent)
	{
		ReminderToast reminderToast = this;
		Theme T = Theme.Current();
		float num = (float)DeviceDpi / 96f;
		FormBorderStyle = FormBorderStyle.None;
		ShowInTaskbar = false;
		TopMost = true;
		StartPosition = FormStartPosition.Manual;
		AutoScaleMode = AutoScaleMode.None;
		BackColor = T.Card;
		Size = new Size((int)(320f * num), (int)(110f * num));
		Label label = new Label
		{
			Text = Native.Glyph(header),
			ForeColor = T.Sub,
			AutoSize = false,
			Bounds = new Rectangle((int)(14f * num), (int)(10f * num), (int)(290f * num), (int)(22f * num)),
			Font = new Font(UiFont.Name, 12f * num, GraphicsUnit.Pixel)
		};
		Label label2 = new Label
		{
			Text = Native.Glyph(text),
			ForeColor = (accent.IsEmpty ? T.Text : accent),
			AutoSize = false,
			AutoEllipsis = true,
			Bounds = new Rectangle((int)(14f * num), (int)(34f * num), (int)(290f * num), (int)(30f * num)),
			Font = new Font(UiFont.Name, 16f * num, FontStyle.Bold, GraphicsUnit.Pixel)
		};
		Button button = new Button
		{
			Text = "知道了",
			FlatStyle = FlatStyle.Flat,
			BackColor = T.Accent,
			ForeColor = T.AccentText,
			Bounds = new Rectangle((int)(220f * num), (int)(70f * num), (int)(86f * num), (int)(30f * num)),
			Font = new Font(UiFont.Name, 13f * num, GraphicsUnit.Pixel)
		};
		button.FlatAppearance.BorderSize = 0;
		button.Click += (object? _, EventArgs _) =>
		{
			reminderToast.Close();
		};
		if (!string.IsNullOrEmpty(url))
		{
			Button button2 = new Button
			{
				Text = "查看详情",
				FlatStyle = FlatStyle.Flat,
				ForeColor = T.Text,
				BackColor = T.Back,
				Bounds = new Rectangle((int)(126f * num), (int)(70f * num), (int)(86f * num), (int)(30f * num)),
				Font = new Font(UiFont.Name, 13f * num, GraphicsUnit.Pixel)
			};
			button2.FlatAppearance.BorderSize = 0;
			button2.Click += (object? _, EventArgs _) =>
			{
				try
				{
					Process.Start(new ProcessStartInfo(url)
					{
						UseShellExecute = true
					})?.Dispose();
				}
				catch
				{
				}
				reminderToast.Close();
			};
			Controls.Add(button2);
			Font font = label2.Font;
			label2.Font = new Font(UiFont.Name, 13.5f * num, FontStyle.Bold, GraphicsUnit.Pixel);
			font.Dispose();
			Height = (int)(132f * num);
			label2.Height = (int)(52f * num);
			button.Top = (button2.Top = (int)(92f * num));
		}
		Controls.AddRange(new Control[3] { label, label2, button });
		FontOwner.Track(this);
		Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
		int num3 = (int)(12f * num);
		Location = new Point(workingArea.Right - Width - num3, workingArea.Bottom - Height - num3 - Open.Count * (Height + num3));
		Open.Add(this);
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			Open.Remove(reminderToast);
		};
		Shown += (object? _, EventArgs _) =>
		{
			Native.StyleWin11(reminderToast.Handle, T.Dark);
		};
	}

	public ReminderToast AutoClose(int seconds)
	{
		Timer t = new Timer
		{
			Interval = seconds * 1000
		};
		t.Tick += (object? _, EventArgs _) =>
		{
			t.Stop();
			t.Dispose();
			if (!IsDisposed)
			{
				Close();
			}
		};
		Shown += (object? _, EventArgs _) =>
		{
			t.Start();
		};
		return this;
	}

	public void AddButton(string text, Action click)
	{
		Theme theme = Theme.Current();
		float num = (float)DeviceDpi / 96f;
		Button button = Controls.OfType<Button>().FirstOrDefault((Button b) => b.Text == "知道了");
		Button button2 = new Button
		{
			Text = text,
			FlatStyle = FlatStyle.Flat,
			ForeColor = theme.Text,
			BackColor = theme.Back,
			Font = button?.Font,
			Bounds = new Rectangle((int)(126f * num), button?.Top ?? ((int)(70f * num)), (int)(86f * num), (int)(30f * num))
		};
		button2.FlatAppearance.BorderSize = 0;
		button2.Click += (object? _, EventArgs _) =>
		{
			Close();
			click?.Invoke();
		};
		Controls.Add(button2);
	}

	public void Persist(TimeSpan every, TimeSpan max, Action again)
	{
		DateTime start = DateTime.Now;
		Timer t = new Timer
		{
			Interval = (int)Math.Max(15000.0, every.TotalMilliseconds)
		};
		t.Tick += (object? _, EventArgs _) =>
		{
			if (IsDisposed || DateTime.Now - start > max)
			{
				t.Stop();
				t.Dispose();
				return;
			}
			try
			{
				again?.Invoke();
				SystemSounds.Exclamation.Play();
				TopMost = false;
				TopMost = true;
			}
			catch
			{
			}
		};
		t.Start();
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			t.Stop();
			t.Dispose();
		};
		foreach (Control control in Controls)
		{
			if (control is Label label && label.ForeColor == Theme.Current().Sub)
			{
				label.Text += "（持续提醒，点“知道了”停止）";
			}
		}
	}
}
