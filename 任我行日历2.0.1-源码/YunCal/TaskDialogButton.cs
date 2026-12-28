namespace YunCal;

public class TaskDialogButton
{
	public static readonly TaskDialogButton Cancel = new TaskDialogButton("取消");

	public static readonly TaskDialogButton OK = new TaskDialogButton("确定");

	public string Text { get; }

	public TaskDialogButton(string text)
	{
		Text = text;
	}
}
