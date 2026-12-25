using System;
using System.Drawing;
using System.Windows.Forms;

namespace YunCal;

/// <summary>待办事项编辑对话框（标题 / 备注 / 截止日期 / 优先级 / 重要）。</summary>
public sealed class TodoEditForm : Form
{
    public bool Deleted { get; private set; }

    /// <summary>新建模式时保存的最终事项。</summary>
    public TodoItem? Result { get; private set; }

    private readonly TodoItem _item;

    public TodoEditForm(TodoItem item, bool isNew = false)
    {
        _item = item;
        Text = isNew ? "新增事项" : "编辑事项";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = (MinimizeBox = false);
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Font = new Font(UiFont.Name, 9.5f);
        TopMost = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        TableLayoutPanel tl = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            Padding = new Padding(12),
            Dock = DockStyle.Fill
        };
        tl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        tl.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        TextBox title = new TextBox { Text = item.Title, Width = 300 };
        TextBox note = new TextBox { Text = item.Note, Width = 300, Multiline = true, Height = 60 };
        CheckBox hasDue = new CheckBox { Text = "设置截止日期", AutoSize = true, Checked = !string.IsNullOrEmpty(item.Due) };
        DateTimePicker due = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "yyyy-MM-dd",
            Width = 130,
            Enabled = hasDue.Checked,
            Value = item.DueDate ?? DateTime.Today
        };
        hasDue.CheckedChanged += (object _, EventArgs _) => due.Enabled = hasDue.Checked;
        ComboBox pri = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
        pri.Items.AddRange(TodoItem.PriNames);
        pri.SelectedIndex = Math.Max(0, Math.Min(3, item.Priority));
        CheckBox imp = new CheckBox { Text = "重要", AutoSize = true, Checked = item.Important };

        Row("标题", title);
        Row("备注", note);
        Row("截止日期", new FlowLayoutPanel { AutoSize = true, WrapContents = false, Controls = { hasDue, due } });
        Row("优先级", pri);
        Row("", imp);

        Button ok = new Button { Text = "保存", AutoSize = true, DialogResult = DialogResult.OK };
        Button cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
        Button del = new Button { Text = "删除", AutoSize = true, ForeColor = Color.Firebrick };
        del.Click += (object _, EventArgs _) =>
        {
            if (MessageBox.Show(this, "删除事项「" + item.Title + "」？", "任我行日历", MessageBoxButtons.OKCancel) == DialogResult.OK)
            {
                Deleted = true;
                DialogResult = DialogResult.OK;
            }
        };
        FlowLayoutPanel bottom = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8)
        };
        bottom.Controls.AddRange(new Control[] { cancel, ok, del });
        Controls.Add(tl);
        Controls.Add(bottom);
        AcceptButton = ok;
        CancelButton = cancel;
        FormClosing += (object _, FormClosingEventArgs e) =>
        {
            if (DialogResult == DialogResult.OK && !Deleted)
            {
                if (title.Text.Trim().Length == 0)
                {
                    e.Cancel = true;
                    title.Focus();
                    return;
                }
                var target = Result ?? item;
                target.Title = title.Text.Trim();
                if (isNew) { target.Note = note.Text.Trim(); target.Due = hasDue.Checked ? due.Value.ToString("yyyy-MM-dd") : ""; target.Priority = pri.SelectedIndex; target.Important = imp.Checked; Result = target; return; }
                item.Title = title.Text.Trim();
                item.Note = note.Text.Trim();
                item.Due = hasDue.Checked ? due.Value.ToString("yyyy-MM-dd") : "";
                item.Priority = pri.SelectedIndex;
                item.Important = imp.Checked;
                item.Touch();
            }
        };

        void Row(string l, Control c)
        {
            tl.Controls.Add(new Label { Text = l, AutoSize = true, Margin = new Padding(3, 7, 10, 3) });
            tl.Controls.Add(c);
        }
    }
}
