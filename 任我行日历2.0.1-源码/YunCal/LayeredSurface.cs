using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace YunCal;

internal sealed class LayeredSurface : IDisposable
{
	private struct BITMAPINFOHEADER
	{
		public int biSize;

		public int biWidth;

		public int biHeight;

		public short biPlanes;

		public short biBitCount;

		public int biCompression;

		public int biSizeImage;

		public int biXPelsPerMeter;

		public int biYPelsPerMeter;

		public int biClrUsed;

		public int biClrImportant;
	}

	private nint _dc;

	private nint _hbmp;

	private nint _old;

	private nint _bits;

	private Bitmap? _bmp;

	public int Width { get; private set; }

	public int Height { get; private set; }

	[DllImport("gdi32.dll")]
	private static extern nint CreateDIBSection(nint dc, ref BITMAPINFOHEADER bi, uint usage, out nint bits, nint sec, uint off);

	public Graphics Begin(int w, int h)
	{
		if (w != Width || h != Height || _bmp == null)
		{
			Alloc(w, h);
		}
		Graphics graphics = Graphics.FromImage(_bmp);
		graphics.Clear(Color.Transparent);
		return graphics;
	}

	private void Alloc(int w, int h)
	{
		Free();
		Width = Math.Max(1, w);
		Height = Math.Max(1, h);
		nint dC = Native.GetDC(IntPtr.Zero);
		_dc = Native.CreateCompatibleDC(dC);
		Native.ReleaseDC(IntPtr.Zero, dC);
		BITMAPINFOHEADER bi = new BITMAPINFOHEADER
		{
			biSize = Marshal.SizeOf<BITMAPINFOHEADER>(),
			biWidth = Width,
			biHeight = -Height,
			biPlanes = 1,
			biBitCount = 32
		};
		_hbmp = CreateDIBSection(_dc, ref bi, 0u, out _bits, IntPtr.Zero, 0u);
		_old = Native.SelectObject(_dc, _hbmp);
		_bmp = new Bitmap(Width, Height, Width * 4, PixelFormat.Format32bppPArgb, _bits);
	}

	public void Push(nint hwnd, Point? pos = null)
	{
		if (_dc == IntPtr.Zero || hwnd == IntPtr.Zero)
		{
			return;
		}
		Native.SIZE psize = new Native.SIZE(Width, Height);
		Native.POINT pptSrc = new Native.POINT(0, 0);
		Native.BLENDFUNCTION pblend = new Native.BLENDFUNCTION
		{
			BlendOp = 0,
			SourceConstantAlpha = byte.MaxValue,
			AlphaFormat = 1
		};
		if (pos.HasValue)
		{
			Point valueOrDefault = pos.GetValueOrDefault();
			nint num = Marshal.AllocHGlobal(8);
			try
			{
				Marshal.StructureToPtr(new Native.POINT(valueOrDefault.X, valueOrDefault.Y), num, fDeleteOld: false);
				Native.UpdateLayeredWindow(hwnd, IntPtr.Zero, num, ref psize, _dc, ref pptSrc, 0, ref pblend, 2);
				return;
			}
			finally
			{
				Marshal.FreeHGlobal(num);
			}
		}
		Native.UpdateLayeredWindow(hwnd, IntPtr.Zero, IntPtr.Zero, ref psize, _dc, ref pptSrc, 0, ref pblend, 2);
	}

	private void Free()
	{
		_bmp?.Dispose();
		_bmp = null;
		if (_dc != IntPtr.Zero)
		{
			if (_old != IntPtr.Zero)
			{
				Native.SelectObject(_dc, _old);
			}
			Native.DeleteDC(_dc);
		}
		if (_hbmp != IntPtr.Zero)
		{
			Native.DeleteObject(_hbmp);
		}
		_dc = (_hbmp = (_old = (_bits = IntPtr.Zero)));
		int width = (Height = 0);
		Width = width;
	}

	public void Dispose()
	{
		Free();
	}
}
