using System;

namespace YunCal;

internal static class Math
{
	public const double PI = System.Math.PI;

	public const double E = System.Math.E;

	public static int Clamp(int v, int lo, int hi)
	{
		if (v >= lo)
		{
			if (v <= hi)
			{
				return v;
			}
			return hi;
		}
		return lo;
	}

	public static long Clamp(long v, long lo, long hi)
	{
		if (v >= lo)
		{
			if (v <= hi)
			{
				return v;
			}
			return hi;
		}
		return lo;
	}

	public static double Clamp(double v, double lo, double hi)
	{
		if (!(v < lo))
		{
			if (!(v > hi))
			{
				return v;
			}
			return hi;
		}
		return lo;
	}

	public static float Clamp(float v, float lo, float hi)
	{
		if (!(v < lo))
		{
			if (!(v > hi))
			{
				return v;
			}
			return hi;
		}
		return lo;
	}

	public static int Max(int a, int b)
	{
		return System.Math.Max(a, b);
	}

	public static long Max(long a, long b)
	{
		return System.Math.Max(a, b);
	}

	public static uint Max(uint a, uint b)
	{
		return System.Math.Max(a, b);
	}

	public static double Max(double a, double b)
	{
		return System.Math.Max(a, b);
	}

	public static float Max(float a, float b)
	{
		return System.Math.Max(a, b);
	}

	public static int Min(int a, int b)
	{
		return System.Math.Min(a, b);
	}

	public static long Min(long a, long b)
	{
		return System.Math.Min(a, b);
	}

	public static uint Min(uint a, uint b)
	{
		return System.Math.Min(a, b);
	}

	public static double Min(double a, double b)
	{
		return System.Math.Min(a, b);
	}

	public static float Min(float a, float b)
	{
		return System.Math.Min(a, b);
	}

	public static int Abs(int a)
	{
		return System.Math.Abs(a);
	}

	public static long Abs(long a)
	{
		return System.Math.Abs(a);
	}

	public static double Abs(double a)
	{
		return System.Math.Abs(a);
	}

	public static float Abs(float a)
	{
		return System.Math.Abs(a);
	}

	public static double Round(double a)
	{
		return System.Math.Round(a);
	}

	public static double Round(double a, int d)
	{
		return System.Math.Round(a, d);
	}

	public static double Round(double a, MidpointRounding m)
	{
		return System.Math.Round(a, m);
	}

	public static double Round(double a, int d, MidpointRounding m)
	{
		return System.Math.Round(a, d, m);
	}

	public static decimal Round(decimal a)
	{
		return System.Math.Round(a);
	}

	public static decimal Round(decimal a, int d)
	{
		return System.Math.Round(a, d);
	}

	public static double Ceiling(double a)
	{
		return System.Math.Ceiling(a);
	}

	public static double Floor(double a)
	{
		return System.Math.Floor(a);
	}

	public static double Sin(double a)
	{
		return System.Math.Sin(a);
	}

	public static double Cos(double a)
	{
		return System.Math.Cos(a);
	}

	public static double Asin(double a)
	{
		return System.Math.Asin(a);
	}

	public static double Atan2(double y, double x)
	{
		return System.Math.Atan2(y, x);
	}

	public static double Exp(double a)
	{
		return System.Math.Exp(a);
	}

	public static double Pow(double a, double b)
	{
		return System.Math.Pow(a, b);
	}

	public static double Sqrt(double a)
	{
		return System.Math.Sqrt(a);
	}

	public static double Log(double a)
	{
		return System.Math.Log(a);
	}

	public static double Tanh(double a)
	{
		return System.Math.Tanh(a);
	}

	public static int Sign(double a)
	{
		return System.Math.Sign(a);
	}
}
