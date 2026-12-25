using System.Drawing;
using System.Windows.Forms;

namespace YunCal;

public sealed class HotkeyBox : TextBox
{
	public HotkeyBox()
	{
		ReadOnly = true;
		BackColor = SystemColors.Window;
		Cursor = Cursors.Hand;
		PlaceholderText = "点此后按组合键";
		ShortcutsEnabled = false;
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		Keys keys = keyData & Keys.KeyCode;
		Keys keys2 = keyData & Keys.Modifiers;
		bool flag = ((keys == Keys.Back || keys == Keys.Delete) ? true : false);
		if (flag && keys2 == Keys.None)
		{
			Text = "";
			return true;
		}
		if (keys == Keys.Tab && keys2 == Keys.None)
		{
			return base.ProcessCmdKey(ref msg, keyData);
		}
		if (((uint)(keys - 16) <= 2u || (uint)(keys - 91) <= 1u) ? true : false)
		{
			return true;
		}
		bool flag2 = keys >= Keys.F1 && keys <= Keys.F24;
		if (keys2 == Keys.None && !flag2)
		{
			Text = "";
			PlaceholderText = "需要配合 Ctrl / Alt / Shift";
			return true;
		}
		Text = HotkeyManager.Format(keys2, keys);
		return true;
	}
}
