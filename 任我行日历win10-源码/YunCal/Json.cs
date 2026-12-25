using System.Text.Json;

namespace YunCal;

internal static class Json
{
	public static JsonElement Root(string text)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(text);
		return jsonDocument.RootElement.Clone();
	}
}
