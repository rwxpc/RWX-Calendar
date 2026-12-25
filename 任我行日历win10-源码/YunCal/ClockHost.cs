using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace YunCal;

internal sealed class ClockHost
{
	private TaskbarClock _c;

	private WindowsFormsSynchronizationContext _ctx;

	private volatile bool _stopped;

	public Rectangle ScreenBounds => _c?.ScreenBounds ?? Rectangle.Empty;

	public string Status => _c?.Status ?? "";

	public event Action LeftClick;

	public event Action RightClick;

	public event Action HoverEnter;

	public event Action HoverLeave;

	public ClockHost(AppSettings s)
	{
		ClockHost clockHost = this;
		ManualResetEventSlim ready = new ManualResetEventSlim();
		try
		{
			Exception err = null;
			Thread thread = new Thread(() =>
			{
				try
				{
					clockHost._ctx = new WindowsFormsSynchronizationContext();
					SynchronizationContext.SetSynchronizationContext(clockHost._ctx);
					clockHost._c = new TaskbarClock(s);
					clockHost._c.LeftClick += () =>
					{
						ToUi(clockHost.LeftClick);
					};
					clockHost._c.RightClick += () =>
					{
						ToUi(clockHost.RightClick);
					};
					clockHost._c.HoverEnter += () =>
					{
						ToUi(clockHost.HoverEnter);
					};
					clockHost._c.HoverLeave += () =>
					{
						ToUi(clockHost.HoverLeave);
					};
					System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
					timer.Interval = 250;
					timer.Tick += (object? _, EventArgs _) =>
					{
						if (clockHost._stopped)
						{
							return;
						}
						try
						{
							clockHost._c.Tick(DateTime.Now, force: false);
						}
						catch (Exception e)
						{
							Program.Log(e);
						}
					};
					timer.Start();
				}
				catch (Exception ex)
				{
					err = ex;
				}
				ready.Set();
				if (err == null)
				{
					Application.Run();
				}
			});
			thread.IsBackground = true;
			thread.Name = "YunCal.Taskbar";
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			ready.Wait();
			if (err != null)
			{
				throw err;
			}
		}
		finally
		{
			if (ready != null)
			{
				((IDisposable)ready).Dispose();
			}
		}
	}

	private static void ToUi(Action a)
	{
		if (a == null)
		{
			return;
		}
		Program.Ui?.Post((object? _) =>
		{
			try
			{
				a();
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
		}, null);
	}

	private void Post(Action<TaskbarClock> a)
	{
		if (_stopped)
		{
			return;
		}
		_ctx.Post((object? _) =>
		{
			if (_stopped)
			{
				return;
			}
			try
			{
				a(_c);
			}
			catch (Exception e)
			{
				Program.Log(e);
			}
		}, null);
	}

	public void Tick(DateTime now, bool force)
	{
		if (force)
		{
			Post((TaskbarClock c) =>
			{
				c.Tick(DateTime.Now, force: true);
			});
		}
	}

	public void Reset()
	{
		Post((TaskbarClock c) =>
		{
			c.Reset();
		});
	}

	public void Dispose()
	{
		if (_stopped)
		{
			return;
		}
		_stopped = true;
		ManualResetEventSlim done = new ManualResetEventSlim();
		try
		{
			_ctx.Post((object? _) =>
			{
				try
				{
					_c.Dispose();
				}
				catch (Exception e)
				{
					Program.Log(e);
				}
				done.Set();
				Application.ExitThread();
			}, null);
			if (!done.Wait(4000))
			{
				SysClock.RestoreStandalone(AppCore.Settings);
			}
		}
		catch
		{
			try
			{
				SysClock.RestoreStandalone(AppCore.Settings);
			}
			catch
			{
			}
		}
	}
}
