using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace YunCal;

internal static class Win7Ext
{
	public static void Deconstruct<K, V>(this KeyValuePair<K, V> kv, out K k, out V v)
	{
		k = kv.Key;
		v = kv.Value;
	}

	public static bool Contains(this string s, string v, StringComparison c)
	{
		return s.IndexOf(v, c) >= 0;
	}

	public static bool Contains(this string s, char c)
	{
		return s.IndexOf(c) >= 0;
	}

	public static string Replace(this string s, string a, string b, StringComparison c)
	{
		StringBuilder stringBuilder = new StringBuilder();
		int num = 0;
		int num2;
		while ((num2 = s.IndexOf(a, num, c)) >= 0)
		{
			stringBuilder.Append(s, num, num2 - num).Append(b);
			num = num2 + a.Length;
		}
		return stringBuilder.Append(s, num, s.Length - num).ToString();
	}

	public static string[] Split(this string s, char c, StringSplitOptions o)
	{
		return s.Split(new char[1] { c }, o);
	}

	public static string[] Split(this string s, char c, int n, StringSplitOptions o = StringSplitOptions.None)
	{
		return s.Split(new char[1] { c }, n, o);
	}

	public static string[] Split(this string s, string sep, StringSplitOptions o = StringSplitOptions.None)
	{
		return s.Split(new string[1] { sep }, o);
	}

	public static bool StartsWith(this string s, char c)
	{
		if (s.Length > 0)
		{
			return s[0] == c;
		}
		return false;
	}

	public static bool EndsWith(this string s, char c)
	{
		if (s.Length > 0)
		{
			return s[s.Length - 1] == c;
		}
		return false;
	}

	public static string ReplaceLineEndings(this string s, string n)
	{
		return s.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", n);
	}

	public static Task<string> GetStringAsync(this HttpClient h, string url, CancellationToken ct)
	{
		return GetStr(h, url, ct);
	}

	private static async Task<string> GetStr(HttpClient h, string url, CancellationToken ct)
	{
		using HttpResponseMessage r = await h.GetAsync(url, ct).ConfigureAwait(continueOnCapturedContext: false);
		r.EnsureSuccessStatusCode();
		return await r.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false);
	}

	public static Task<string> ReadAsStringAsync(this HttpContent c, CancellationToken ct)
	{
		return c.ReadAsStringAsync();
	}

	public static Task<byte[]> ReadAsByteArrayAsync(this HttpContent c, CancellationToken ct)
	{
		return c.ReadAsByteArrayAsync();
	}

	public static Task<Stream> ReadAsStreamAsync(this HttpContent c, CancellationToken ct)
	{
		return c.ReadAsStreamAsync();
	}

	public static Stream ReadAsStream(this HttpContent c, CancellationToken ct)
	{
		return c.ReadAsStreamAsync().GetAwaiter().GetResult();
	}

	public static Stream ReadAsStream(this HttpContent c)
	{
		return c.ReadAsStreamAsync().GetAwaiter().GetResult();
	}

	public static HttpResponseMessage Send(this HttpClient h, HttpRequestMessage r)
	{
		return Task.Run(() => h.SendAsync(r)).GetAwaiter().GetResult();
	}

	public static HttpResponseMessage Send(this HttpClient h, HttpRequestMessage r, HttpCompletionOption o)
	{
		return Task.Run(() => h.SendAsync(r, o)).GetAwaiter().GetResult();
	}

	public static void ReadExactly(this Stream s, byte[] b)
	{
		int num;
		for (int i = 0; i < b.Length; i += num)
		{
			num = s.Read(b, i, b.Length - i);
			if (num <= 0)
			{
				throw new EndOfStreamException();
			}
		}
	}

	public static Task WaitForExitAsync(this Process p, CancellationToken ct = default(CancellationToken))
	{
		TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
		p.EnableRaisingEvents = true;
		p.Exited += (object _, EventArgs _) =>
		{
			tcs.TrySetResult(result: true);
		};
		if (p.HasExited)
		{
			tcs.TrySetResult(result: true);
		}
		if (ct.CanBeCanceled)
		{
			ct.Register(() =>
			{
				tcs.TrySetCanceled();
			});
		}
		return tcs.Task;
	}

	public static IEnumerable<T> DistinctBy<T, K>(this IEnumerable<T> src, Func<T, K> key)
	{
		HashSet<K> seen = new HashSet<K>();
		foreach (T item in src)
		{
			if (seen.Add(key(item)))
			{
				yield return item;
			}
		}
	}

	public static bool TryAdd<K, V>(this Dictionary<K, V> d, K k, V v)
	{
		if (d.ContainsKey(k))
		{
			return false;
		}
		d.Add(k, v);
		return true;
	}

	public static V GetValueOrDefault<K, V>(this IDictionary<K, V> d, K k, V def = default(V))
	{
		if (!d.TryGetValue(k, out V value))
		{
			return def;
		}
		return value;
	}

	public static HashSet<T> ToHashSet<T>(this IEnumerable<T> s, IEqualityComparer<T> c = null)
	{
		return new HashSet<T>(s, c);
	}

	public static IEnumerable<T[]> Chunk<T>(this IEnumerable<T> s, int n)
	{
		List<T> l = new List<T>(n);
		foreach (T item in s)
		{
			l.Add(item);
			if (l.Count == n)
			{
				yield return l.ToArray();
				l.Clear();
			}
		}
		if (l.Count > 0)
		{
			yield return l.ToArray();
		}
	}

	public static T MaxBy<T, K>(this IEnumerable<T> s, Func<T, K> k)
	{
		return s.OrderByDescending(k).FirstOrDefault();
	}

	public static T MinBy<T, K>(this IEnumerable<T> s, Func<T, K> k)
	{
		return s.OrderBy(k).FirstOrDefault();
	}

	public static TimeSpan Multiply(this TimeSpan t, double f)
	{
		return TimeSpan.FromTicks((long)((double)t.Ticks * f));
	}

	public static void Restart(this System.Windows.Forms.Timer t)
	{
		t.Stop();
		t.Start();
	}
}
