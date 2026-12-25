using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YunCal;

public sealed class AlarmRingForm : Form
{
	private readonly AppSettings S;

	private readonly AlarmItem A;

	private readonly bool _test;

	private readonly CancellationTokenSource _cts = new CancellationTokenSource();

	private readonly Label _state;

	protected override bool ShowWithoutActivation => true;

	public AlarmRingForm(AppSettings s, AlarmItem a, bool snoozed, bool test)
	{
		S = s;
		A = a;
		_test = test;
		Theme T = Theme.Current();
		float K = (float)DeviceDpi / 96f;
		FormBorderStyle = FormBorderStyle.None;
		ShowInTaskbar = true;
		TopMost = true;
		StartPosition = FormStartPosition.Manual;
		AutoScaleMode = AutoScaleMode.None;
		BackColor = T.Card;
		Size = new Size(Px(340f), Px(176f));
		Text = "任我行日历 闹钟";
		try
		{
			Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
		}
		catch
		{
		}
		Label label = new Label
		{
			Text = Native.Glyph((test ? "\ud83d\udd14 试听闹钟" : (snoozed ? "⏰ 闹钟（稍后提醒）" : "⏰ 闹钟")) + "  " + DateTime.Now.ToString("M月d日 dddd")),
			ForeColor = T.Sub,
			AutoSize = false,
			Bounds = new Rectangle(Px(14f), Px(10f), Px(312f), Px(20f)),
			Font = new Font(UiFont.Name, 12f * K, GraphicsUnit.Pixel)
		};
		Label label2 = new Label
		{
			Text = a.TimeText,
			ForeColor = T.Accent,
			AutoSize = false,
			Bounds = new Rectangle(Px(12f), Px(30f), Px(130f), Px(50f)),
			Font = new Font(UiFont.Name, 38f * K, FontStyle.Bold, GraphicsUnit.Pixel)
		};
		Label label3 = new Label
		{
			Text = (string.IsNullOrWhiteSpace(a.Label) ? "闹钟" : a.Label),
			ForeColor = T.Text,
			AutoSize = false,
			AutoEllipsis = true,
			Bounds = new Rectangle(Px(146f), Px(36f), Px(184f), Px(24f)),
			Font = new Font(UiFont.Name, 16f * K, FontStyle.Bold, GraphicsUnit.Pixel)
		};
		Label label4 = new Label
		{
			Text = (a.Detail ?? ""),
			ForeColor = T.Sub,
			AutoSize = false,
			AutoEllipsis = true,
			Bounds = new Rectangle(Px(146f), Px(60f), Px(184f), Px(36f)),
			Font = new Font(UiFont.Name, 12f * K, GraphicsUnit.Pixel)
		};
		_state = new Label
		{
			Text = "",
			ForeColor = T.Sub,
			AutoSize = false,
			Bounds = new Rectangle(Px(14f), Px(98f), Px(312f), Px(18f)),
			Font = new Font(UiFont.Name, 11f * K, GraphicsUnit.Pixel)
		};
		int sn = Math.Clamp(S.AlarmSnooze, 1, 60);
		Button button = Btn($"稍后 {sn} 分钟", primary: false, 14, 150);
		Button button2 = Btn("关闭闹钟", primary: true, 176, 150);
		button.Visible = !test;
		if (test)
		{
			button2.Text = "停止";
		}
		button.Click += (object? _, EventArgs _) =>
		{
			A.SnoozeUntil = DateTime.Now.AddMinutes(sn);
			S.Save();
			AlarmService.NotifyChanged();
			StopAndClose();
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			StopAndClose();
		};
		Controls.AddRange(new Control[7] { label, label2, label3, label4, _state, button, button2 });
		FontOwner.Track(this);
		Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
		Location = new Point(workingArea.Right - Width - Px(12f), workingArea.Bottom - Height - Px(12f));
		Shown += (object? _, EventArgs _) =>
		{
			Native.StyleWin11(Handle, T.Dark);
		};
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			try
			{
				_cts.Cancel();
			}
			catch
			{
			}
		};
		KeyPreview = true;
		KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Escape)
			{
				StopAndClose();
			}
		};
		Button Btn(string t, bool primary, int x, int w)
		{
			Button button3 = new Button();
			button3.Text = t;
			button3.FlatStyle = FlatStyle.Flat;
			button3.BackColor = (primary ? T.Accent : T.Back);
			button3.ForeColor = (primary ? T.AccentText : T.Text);
			button3.Bounds = new Rectangle(Px(x), Px(126f), Px(w), Px(36f));
			button3.Font = new Font(UiFont.Name, 14f * K, GraphicsUnit.Pixel);
			button3.FlatAppearance.BorderSize = 0;
			return button3;
		}
		int Px(float v)
		{
			return (int)(v * K);
		}
	}

	private void SetState(string t)
	{
		try
		{
			if (IsHandleCreated && !IsDisposed)
			{
				BeginInvoke(() =>
				{
					_state.Text = t;
				});
			}
		}
		catch
		{
		}
	}

	public void StopAndClose()
	{
		try
		{
			_cts.Cancel();
		}
		catch
		{
		}
		Chime.StopPlayback();
		if (!IsDisposed)
		{
			Close();
		}
	}

	public void StartSound()
	{
		CancellationToken token = _cts.Token;
		bool voice = S.AlarmVoice && A.Voice;
		string text = A.Speech(A.Weather);
		int rounds = Math.Clamp(S.AlarmRounds, 1, 10);
		if (Chime.ChimeBusy)
		{
			SetState("正在整点报时，报完后响铃…");
		}
		else if (Chime.Busy)
		{
			SetState("正在播报，播完后响铃…");
		}
		byte[] speech = null;
		bool synthDone = false;
		if (voice)
		{
			Task.Run(() =>
			{
				try
				{
					speech = WeatherVoice.RenderSpeech(S, text);
				}
				catch (Exception e)
				{
					Program.Log(e);
				}
				synthDone = true;
			});
		}
		SoundQueue.Add((CancellationToken c) =>
		{
			byte[] array = AlarmService.RingWav(A);
			for (int i = 1; i <= rounds; i++)
			{
				if (c.IsCancellationRequested)
				{
					break;
				}
				if (array != null)
				{
					SetState($"响铃中（第 {i}/{rounds} 轮）");
					SoundQueue.PlayBlocking(array, c);
				}
				if (c.IsCancellationRequested)
				{
					return;
				}
				if (voice)
				{
					DateTime dateTime = DateTime.Now.AddSeconds(12.0);
					while (!synthDone && DateTime.Now < dateTime && !c.IsCancellationRequested)
					{
						Thread.Sleep(100);
					}
					SetState("正在播报闹钟详情…");
					if (speech != null)
					{
						SoundQueue.PlayBlocking(speech, c);
					}
					else
					{
						Chime.SpeakSync(text, c);
					}
				}
				if (array == null && !voice)
				{
					break;
				}
				if (i < rounds)
				{
					for (int j = 0; j < 15; j++)
					{
						if (c.IsCancellationRequested)
						{
							break;
						}
						Thread.Sleep(100);
					}
				}
			}
			SetState(c.IsCancellationRequested ? "" : "已响完，可关闭");
		}, token);
	}
}
