namespace YunCal;

public static class FontUtil
{
	private static string _last;

	private static string _lastOk;

	public static string Ok(string name)
	{
		if (name == _last)
		{
			return _lastOk;
		}
		_last = name;
		_lastOk = ((!string.IsNullOrWhiteSpace(name) && FontCache.Has(name.Trim())) ? name.Trim() : UiFont.Name);
		return _lastOk;
	}
}
