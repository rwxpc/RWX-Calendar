using System;
using System.Drawing;
using System.Windows.Forms;

namespace YunCal;

public class IcsDialog : Form
{
	public IcsDialog(IcsSub x)
	{
		IcsDialog icsDialog = this;
		Text = (string.IsNullOrEmpty(x.Url) ? "添加订阅日历" : "修改订阅日历");
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = (MinimizeBox = false);
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		AutoScaleMode = AutoScaleMode.Dpi;
		AutoScaleDimensions = new SizeF(96f, 96f);
		Font = new Font(UiFont.Name, 9f);
		AutoSize = true;
		AutoSizeMode = AutoSizeMode.GrowAndShrink;
		TableLayoutPanel t = new TableLayoutPanel
		{
			AutoSize = true,
			ColumnCount = 2,
			Padding = new Padding(12),
			Dock = DockStyle.Fill
		};
		TextBox name = new TextBox
		{
			Width = 380,
			Text = x.Name
		};
		TextBox url = new TextBox
		{
			Width = 380,
			Text = x.Url
		};
		CheckBox on = new CheckBox
		{
			Text = "启用",
			AutoSize = true,
			Checked = x.Enabled
		};
		CheckBox remind = new CheckBox
		{
			Text = "有具体时间的日程到点弹窗提醒",
			AutoSize = true,
			Checked = x.Remind
		};
		Button button = new Button
		{
			Text = "确定",
			AutoSize = true,
			DialogResult = DialogResult.None
		};
		Button button2 = new Button
		{
			Text = "取消",
			AutoSize = true,
			DialogResult = DialogResult.Cancel
		};
		Row("名称", name);
		Row("订阅地址", url);
		t.Controls.Add(new Label());
		t.Controls.Add(on);
		t.Controls.Add(new Label());
		t.Controls.Add(remind);
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			AutoSize = true,
			FlowDirection = FlowDirection.RightToLeft,
			Dock = DockStyle.Fill
		};
		flowLayoutPanel.Controls.AddRange(new Control[2] { button2, button });
		t.Controls.Add(new Label());
		t.Controls.Add(flowLayoutPanel);
		Controls.Add(t);
		AcceptButton = button;
		CancelButton = button2;
		button.Click += (object? _, EventArgs _) =>
		{
			if (!Uri.TryCreate(Ics.NormalizeUrl(url.Text), UriKind.Absolute, out Uri result) || (result.Scheme != "http" && result.Scheme != "https"))
			{
				MessageBox.Show(icsDialog, "请填写 http(s):// 或 webcal:// 开头的订阅地址。", "任我行日历");
			}
			else
			{
				string text = name.Text.Trim();
				if (text.Length == 0)
				{
					text = result.Host;
				}
				if (x.Url != url.Text.Trim())
				{
					x.LastOk = default;
					x.Count = 0;
					x.LastError = "";
				}
				x.Name = text;
				x.Url = url.Text.Trim();
				x.Enabled = on.Checked;
				x.Remind = remind.Checked;
				icsDialog.DialogResult = DialogResult.OK;
				icsDialog.Close();
			}
		};
		void Row(string l, Control c)
		{
			t.Controls.Add(new Label
			{
				Text = l,
				AutoSize = true,
				Anchor = AnchorStyles.Left,
				Margin = new Padding(3, 7, 3, 3)
			});
			t.Controls.Add(c);
		}
	}
}
