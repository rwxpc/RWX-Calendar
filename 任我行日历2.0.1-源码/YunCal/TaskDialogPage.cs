using System.Collections.Generic;

namespace YunCal;

public class TaskDialogPage
{
	public string Caption { get; set; } = "";

	public string Heading { get; set; } = "";

	public string Text { get; set; } = "";

	public TaskDialogIcon Icon { get; set; }

	public List<TaskDialogButton> Buttons { get; } = new List<TaskDialogButton>();

	public List<TaskDialogRadioButton> RadioButtons { get; } = new List<TaskDialogRadioButton>();

	public TaskDialogVerificationCheckBox Verification { get; set; }

	public TaskDialogButton DefaultButton { get; set; }
}
