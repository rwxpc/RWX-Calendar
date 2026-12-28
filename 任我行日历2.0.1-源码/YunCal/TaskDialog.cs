using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace YunCal;

public static class TaskDialog
{
	public static TaskDialogButton ShowDialog(TaskDialogPage page, TaskDialogStartupLocation loc = TaskDialogStartupLocation.CenterScreen)
	{
		TaskDialogButton result = null;
		Form f = new Form
		{
			Text = page.Caption,
			FormBorderStyle = FormBorderStyle.FixedDialog,
			MaximizeBox = false,
			MinimizeBox = false,
			ShowInTaskbar = true,
			StartPosition = FormStartPosition.CenterScreen,
			AutoScaleMode = AutoScaleMode.Dpi,
			AutoSize = true,
			AutoSizeMode = AutoSizeMode.GrowAndShrink,
			Font = new Font("Microsoft YaHei UI", 9f),
			Padding = new Padding(12),
			TopMost = true
		};
		try
		{
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.TopDown,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				WrapContents = false,
				Dock = DockStyle.Fill
			};
			FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.LeftToRight,
				AutoSize = true,
				WrapContents = false
			};
			Icon icon = page.Icon switch
			{
				TaskDialogIcon.Warning => SystemIcons.Warning, 
				TaskDialogIcon.Error => SystemIcons.Error, 
				TaskDialogIcon.Shield => SystemIcons.Shield, 
				TaskDialogIcon.Information => SystemIcons.Information, 
				_ => null, 
			};
			if (icon != null)
			{
				flowLayoutPanel2.Controls.Add(new PictureBox
				{
					Image = icon.ToBitmap(),
					SizeMode = PictureBoxSizeMode.AutoSize,
					Margin = new Padding(0, 2, 10, 0)
				});
			}
			FlowLayoutPanel flowLayoutPanel3 = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.TopDown,
				AutoSize = true,
				WrapContents = false
			};
			if (!string.IsNullOrEmpty(page.Heading))
			{
				flowLayoutPanel3.Controls.Add(new Label
				{
					Text = page.Heading,
					AutoSize = true,
					MaximumSize = new Size(460, 0),
					Font = new Font("Microsoft YaHei UI", 11f),
					ForeColor = Color.FromArgb(0, 51, 153),
					Margin = new Padding(0, 0, 0, 8)
				});
			}
			if (!string.IsNullOrEmpty(page.Text))
			{
				flowLayoutPanel3.Controls.Add(new Label
				{
					Text = page.Text,
					AutoSize = true,
					MaximumSize = new Size(460, 0),
					Margin = new Padding(0, 0, 0, 8)
				});
			}
			flowLayoutPanel2.Controls.Add(flowLayoutPanel3);
			flowLayoutPanel.Controls.Add(flowLayoutPanel2);
			List<(RadioButton, TaskDialogRadioButton)> list = new List<(RadioButton, TaskDialogRadioButton)>();
			foreach (TaskDialogRadioButton radioButton3 in page.RadioButtons)
			{
				RadioButton radioButton = new RadioButton
				{
					Text = radioButton3.Text,
					Checked = radioButton3.Checked,
					AutoSize = true,
					MaximumSize = new Size(500, 0),
					Margin = new Padding((icon != null) ? 42 : 0, 2, 0, 2)
				};
				list.Add((radioButton, radioButton3));
				flowLayoutPanel.Controls.Add(radioButton);
			}
			CheckBox checkBox = null;
			if (page.Verification != null)
			{
				checkBox = new CheckBox
				{
					Text = page.Verification.Text,
					Checked = page.Verification.Checked,
					AutoSize = true,
					Margin = new Padding(0, 10, 0, 4)
				};
				flowLayoutPanel.Controls.Add(checkBox);
			}
			FlowLayoutPanel flowLayoutPanel4 = new FlowLayoutPanel
			{
				FlowDirection = FlowDirection.RightToLeft,
				AutoSize = true,
				WrapContents = false,
				Anchor = AnchorStyles.Right,
				Margin = new Padding(0, 10, 0, 0)
			};
			for (int num = page.Buttons.Count - 1; num >= 0; num--)
			{
				TaskDialogButton src = page.Buttons[num];
				Button button = new Button
				{
					Text = src.Text,
					AutoSize = true,
					MinimumSize = new Size(88, 28),
					Margin = new Padding(6, 0, 0, 0)
				};
				button.Click += (object _, EventArgs _) =>
				{
					result = src;
					f.Close();
				};
				flowLayoutPanel4.Controls.Add(button);
				if (src == page.DefaultButton)
				{
					f.AcceptButton = button;
				}
				if (src == TaskDialogButton.Cancel)
				{
					f.CancelButton = button;
				}
			}
			flowLayoutPanel.Controls.Add(flowLayoutPanel4);
			f.Controls.Add(flowLayoutPanel);
			f.Shown += (object _, EventArgs _) =>
			{
				if (f.AcceptButton is Button button2)
				{
					button2.Focus();
				}
			};
			f.ShowDialog();
			foreach (var item in list)
			{
				var (radioButton2, _) = item;
				item.Item2.Checked = radioButton2.Checked;
			}
			if (checkBox != null)
			{
				page.Verification.Checked = checkBox.Checked;
			}
			return result ?? TaskDialogButton.Cancel;
		}
		finally
		{
			if (f != null)
			{
				((IDisposable)f).Dispose();
			}
		}
	}
}
