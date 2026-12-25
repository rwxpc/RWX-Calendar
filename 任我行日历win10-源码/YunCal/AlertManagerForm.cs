using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace YunCal;

public sealed class AlertManagerForm : Form
{
	private static AlertManagerForm _one;

	private readonly AppSettings S;

	private readonly ListView _cur;

	private readonly ListView _muted;

	private readonly ListView _hist;

	private readonly ComboBox _level = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 140
	};

	private readonly CheckBox _on = new CheckBox
	{
		Text = "启用预警",
		AutoSize = true,
		Margin = new Padding(6, 6, 6, 0)
	};

	private readonly CheckBox _quake = new CheckBox
	{
		Text = "附近地震",
		AutoSize = true,
		Margin = new Padding(6, 6, 6, 0)
	};

	private readonly CheckBox _pop = new CheckBox
	{
		Text = "弹窗提醒",
		AutoSize = true,
		Margin = new Padding(6, 6, 6, 0)
	};

	private readonly CheckBox _voice = new CheckBox
	{
		Text = "语音播报新预警",
		AutoSize = true,
		Margin = new Padding(6, 6, 6, 0)
	};

	private readonly CheckBox _chime = new CheckBox
	{
		Text = "整点报时附带预警",
		AutoSize = true,
		Margin = new Padding(6, 6, 6, 0)
	};

	private readonly Label _status = new Label
	{
		AutoSize = true,
		ForeColor = Color.DimGray,
		Margin = new Padding(8, 7, 0, 0)
	};

	private bool _loading;

	public static void ShowOnce(AppSettings s)
	{
		if (_one == null || _one.IsDisposed)
		{
			_one = new AlertManagerForm(s);
			_one.Show();
		}
		else
		{
			if (_one.WindowState == FormWindowState.Minimized)
			{
				_one.WindowState = FormWindowState.Normal;
			}
			_one.FillAll();
		}
		_one.Activate();
		try
		{
			Native.SetForegroundWindow(_one.Handle);
		}
		catch
		{
		}
	}

	private static ListView List(params (string t, int w)[] cols)
	{
		ListView lv = new ListView
		{
			View = View.Details,
			FullRowSelect = true,
			HideSelection = false,
			Dock = DockStyle.Fill,
			MultiSelect = true
		};
		for (int i = 0; i < cols.Length; i++)
		{
			var (text, width) = cols[i];
			lv.Columns.Add(text, width);
		}
		lv.Resize += (object? _, EventArgs _) =>
		{
			if (lv.Columns.Count > 0)
			{
				lv.Columns[lv.Columns.Count - 1].Width = -2;
			}
		};
		return lv;
	}

	private static Button B(string t)
	{
		return new Button
		{
			Text = Native.Glyph(t),
			AutoSize = true,
			Margin = new Padding(3, 2, 3, 2)
		};
	}

	private static FlowLayoutPanel Bar(DockStyle d)
	{
		return new FlowLayoutPanel
		{
			Dock = d,
			AutoSize = true,
			WrapContents = true,
			Padding = new Padding(4, 4, 4, 2)
		};
	}

	private AlertManagerForm(AppSettings s)
	{
		S = s;
		Text = "任我行日历 预警管理";
		StartPosition = FormStartPosition.CenterScreen;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		Font = new Font(UiFont.Name, 9.5f);
		ClientSize = new Size(780, 540);
		MinimumSize = new Size(620, 420);
		try
		{
			Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath);
		}
		catch
		{
		}
		KeyPreview = true;
		KeyDown += (object? _, KeyEventArgs e) =>
		{
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
		};
		FlowLayoutPanel flowLayoutPanel = Bar(DockStyle.Top);
		_level.Items.AddRange(new object[4] { "全部（含蓝色）", "黄色及以上", "橙色及以上", "仅红色" });
		Button refresh = B("立即刷新");
		flowLayoutPanel.Controls.AddRange(new Control[9]
		{
			_on,
			_quake,
			_pop,
			_voice,
			_chime,
			new Label
			{
				Text = "显示等级",
				AutoSize = true,
				Margin = new Padding(10, 7, 2, 0)
			},
			_level,
			refresh,
			_status
		});
		TabControl tabControl = new TabControl
		{
			Dock = DockStyle.Fill
		};
		TabPage tabPage = new TabPage("当前预警");
		_cur = List(("等级", 56), ("类型", 80), ("预警", 400), ("发布时间", 130), ("状态", 90));
		ColMem.Attach(_cur, "alertCur", S);
		FlowLayoutPanel flowLayoutPanel2 = Bar(DockStyle.Bottom);
		Button open = B("查看详情");
		Button button = B("\ud83d\udd0a 播报");
		Button button2 = B("忽略");
		Button button3 = B("恢复显示");
		Button button4 = B("屏蔽此类");
		Button button5 = B("全部忽略");
		Button button6 = B("全部恢复");
		flowLayoutPanel2.Controls.AddRange(new Control[7] { open, button, button2, button3, button4, button5, button6 });
		tabPage.Controls.Add(_cur);
		tabPage.Controls.Add(flowLayoutPanel2);
		TabPage tabPage2 = new TabPage("屏蔽的类型");
		_muted = List(("预警类型", 200), ("说明", 400));
		ColMem.Attach(_muted, "alertMuted", S);
		FlowLayoutPanel flowLayoutPanel3 = Bar(DockStyle.Bottom);
		ComboBox kind = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDown,
			Width = 140
		};
		kind.Items.AddRange(new object[18]
		{
			"大风", "暴雨", "暴雪", "寒潮", "高温", "大雾", "霾", "道路结冰", "雷电", "雷暴大风",
			"冰雹", "霜冻", "沙尘暴", "干旱", "森林火险", "地质灾害", "台风", "地震"
		});
		Button button7 = B("添加屏蔽");
		Button button8 = B("取消屏蔽");
		flowLayoutPanel3.Controls.AddRange(new Control[5]
		{
			new Label
			{
				Text = "类型",
				AutoSize = true,
				Margin = new Padding(4, 7, 2, 0)
			},
			kind,
			button7,
			button8,
			new Label
			{
				Text = "屏蔽后这类预警不显示、不弹窗、不播报。",
				AutoSize = true,
				ForeColor = Color.DimGray,
				Margin = new Padding(8, 7, 0, 0)
			}
		});
		tabPage2.Controls.Add(_muted);
		tabPage2.Controls.Add(flowLayoutPanel3);
		TabPage tabPage3 = new TabPage("历史预警");
		_hist = List(("收到时间", 130), ("等级", 56), ("预警", 440), ("发布时间", 130));
		ColMem.Attach(_hist, "alertHist", S);
		FlowLayoutPanel flowLayoutPanel4 = Bar(DockStyle.Bottom);
		Button hOpen = B("查看详情");
		Button button9 = B("删除所选");
		Button button10 = B("清空历史");
		flowLayoutPanel4.Controls.AddRange(new Control[4]
		{
			hOpen,
			button9,
			button10,
			new Label
			{
				Text = "最多保留最近 200 条。",
				AutoSize = true,
				ForeColor = Color.DimGray,
				Margin = new Padding(8, 7, 0, 0)
			}
		});
		tabPage3.Controls.Add(_hist);
		tabPage3.Controls.Add(flowLayoutPanel4);
		tabControl.TabPages.AddRange(new TabPage[3] { tabPage, tabPage2, tabPage3 });
		Controls.Add(tabControl);
		Controls.Add(flowLayoutPanel);
		CheckBox[] array = new CheckBox[5] { _on, _quake, _pop, _voice, _chime };
		for (int num = 0; num < array.Length; num++)
		{
			array[num].CheckedChanged += (object? _, EventArgs _) =>
			{
				Opt();
			};
		}
		_level.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			Opt();
		};
		refresh.Click += async (object? _, EventArgs _) =>
		{
			refresh.Enabled = false;
			_status.Text = "刷新中…";
			try
			{
				await Alerts.RefreshAsync(S);
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
			refresh.Enabled = true;
			FillAll();
		};
		open.Click += (object? _, EventArgs _) =>
		{
			foreach (AlertItem item in SelCur().Take(3))
			{
				Go(item.Url);
			}
		};
		_cur.DoubleClick += (object? _, EventArgs _) =>
		{
			open.PerformClick();
		};
		button.Click += (object? _, EventArgs _) =>
		{
			List<AlertItem> list = SelCur();
			if (list.Count == 0)
			{
				list = Alerts.Active.ToList();
			}
			if (list.Count != 0)
			{
				WeatherVoice.Speak(S, "请注意，" + string.Join("。", from a in list.Take(5)
					select a.Title.Replace("（距你约", "，距离约").Replace("公里）", "公里")) + "。", music: false);
			}
		};
		button2.Click += (object? _, EventArgs _) =>
		{
			foreach (AlertItem item2 in SelCur())
			{
				Alerts.Ignore(S, item2, on: true);
			}
			FillAll();
		};
		button3.Click += (object? _, EventArgs _) =>
		{
			foreach (AlertItem item3 in SelCur())
			{
				Alerts.Ignore(S, item3, on: false);
				Alerts.Mute(S, Alerts.Kind(item3), on: false);
			}
			FillAll();
		};
		button4.Click += (object? _, EventArgs _) =>
		{
			foreach (string item4 in SelCur().Select(Alerts.Kind).Distinct())
			{
				Alerts.Mute(S, item4, on: true);
			}
			FillAll();
		};
		button5.Click += (object? _, EventArgs _) =>
		{
			foreach (AlertItem item5 in Alerts.All)
			{
				if (!S.AlertIgnored.Contains(item5.Id))
				{
					S.AlertIgnored.Add(item5.Id);
				}
			}
			S.Save();
			Alerts.Apply(S);
			FillAll();
		};
		button6.Click += (object? _, EventArgs _) =>
		{
			S.AlertIgnored.Clear();
			S.Save();
			Alerts.Apply(S);
			FillAll();
		};
		button7.Click += (object? _, EventArgs _) =>
		{
			string text = kind.Text.Trim();
			if (text.Length != 0)
			{
				Alerts.Mute(S, text, on: true);
				kind.Text = "";
				FillAll();
			}
		};
		button8.Click += (object? _, EventArgs _) =>
		{
			foreach (ListViewItem selectedItem in _muted.SelectedItems)
			{
				Alerts.Mute(S, (string)selectedItem.Tag, on: false);
			}
			FillAll();
		};
		hOpen.Click += (object? _, EventArgs _) =>
		{
			foreach (ListViewItem item6 in _hist.SelectedItems.Cast<ListViewItem>().Take(3))
			{
				Go(((AlertRecord)item6.Tag).Url);
			}
		};
		_hist.DoubleClick += (object? _, EventArgs _) =>
		{
			hOpen.PerformClick();
		};
		button9.Click += (object? _, EventArgs _) =>
		{
			foreach (ListViewItem selectedItem2 in _hist.SelectedItems)
			{
				S.AlertHistory.Remove((AlertRecord)selectedItem2.Tag);
			}
			S.Save();
			FillAll();
		};
		button10.Click += (object? _, EventArgs _) =>
		{
			if (S.AlertHistory.Count != 0 && MessageBox.Show(this, "清空全部历史预警记录？", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
			{
				S.AlertHistory.Clear();
				S.Save();
				FillAll();
			}
		};
		Alerts.Changed += OnChanged;
		FormClosed += (object? _, FormClosedEventArgs _) =>
		{
			Alerts.Changed -= OnChanged;
		};
		FillAll();
		static void Go(string url)
		{
			if (!string.IsNullOrEmpty(url))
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
			}
		}
		void Opt()
		{
			if (!_loading)
			{
				S.AlertEnabled = _on.Checked;
				S.AlertQuake = _quake.Checked;
				S.AlertPopup = _pop.Checked;
				S.AlertVoice = _voice.Checked;
				S.ChimeWithAlert = _chime.Checked;
				S.AlertMinLevel = Math.Max(0, _level.SelectedIndex);
				S.Save();
				Alerts.Apply(S);
				FillAll();
			}
		}
		List<AlertItem> SelCur()
		{
			return (from ListViewItem i in _cur.SelectedItems
				select i.Tag as AlertItem into x
				where x != null
				select x).ToList();
		}
	}

	private void OnChanged()
	{
		try
		{
			if (IsHandleCreated && !IsDisposed)
			{
				BeginInvoke(FillAll);
			}
		}
		catch
		{
		}
	}

	private static string LevelName(string l, bool quake)
	{
		if (quake)
		{
			return "地震";
		}
		return l switch
		{
			"红" => "红色", 
			"橙" => "橙色", 
			"黄" => "黄色", 
			"蓝" => "蓝色", 
			_ => "—", 
		};
	}

	public void FillAll()
	{
		_loading = true;
		_on.Checked = S.AlertEnabled;
		_quake.Checked = S.AlertQuake;
		_pop.Checked = S.AlertPopup;
		_voice.Checked = S.AlertVoice;
		_chime.Checked = S.ChimeWithAlert;
		_level.SelectedIndex = Math.Clamp(S.AlertMinLevel, 0, 3);
		_loading = false;
		_cur.BeginUpdate();
		_cur.Items.Clear();
		foreach (AlertItem item in Alerts.All)
		{
			string text = Alerts.HiddenReason(S, item);
			ListViewItem value = new ListViewItem(new string[5]
			{
				LevelName(item.Level, item.Quake),
				Alerts.Kind(item),
				item.Title,
				item.Time ?? "",
				(text == "") ? "显示中" : text
			})
			{
				Tag = item,
				ForeColor = ((text == "") ? item.Color : Color.Gray)
			};
			_cur.Items.Add(value);
		}
		_cur.EndUpdate();
		_muted.BeginUpdate();
		_muted.Items.Clear();
		foreach (string k in S.AlertMuted)
		{
			int num = Enumerable.Count(Alerts.All, (AlertItem a) => Alerts.Kind(a) == k);
			_muted.Items.Add(new ListViewItem(new string[2]
			{
				k,
				(num > 0) ? $"当前有 {num} 条被屏蔽" : "当前没有这类预警"
			})
			{
				Tag = k
			});
		}
		_muted.EndUpdate();
		_hist.BeginUpdate();
		_hist.Items.Clear();
		foreach (AlertRecord item2 in S.AlertHistory)
		{
			_hist.Items.Add(new ListViewItem(new string[4]
			{
				item2.Received.ToString("yyyy-MM-dd HH:mm"),
				LevelName(item2.Level, item2.Quake),
				item2.Title,
				item2.Time
			})
			{
				Tag = item2
			});
		}
		_hist.EndUpdate();
		int num2 = Alerts.All.Count - Alerts.Active.Count;
		Label status = _status;
		string text2;
		if (S.AlertEnabled)
		{
			text2 = ((Alerts.All.Count == 0) ? ("当前没有生效中的预警" + ((Alerts.Region.Length > 0) ? ("（" + Alerts.Region + "）") : "")) : ($"共 {Alerts.All.Count} 条，显示 {Alerts.Active.Count} 条" + ((num2 > 0) ? $"，隐藏 {num2} 条" : "") + ((Alerts.Region.Length > 0) ? ("（" + Alerts.Region + "）") : "")));
		}
		else
		{
			text2 = "预警已关闭";
		}
		status.Text = text2;
	}
}
