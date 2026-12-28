using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace YunCal;

public class AddCityDialog : Form
{
	public SavedCity Result;

	private readonly TextBox _q = new TextBox
	{
		Width = 260,
		PlaceholderText = "城市/区县，如：北京、成都武侯区"
	};

	private readonly ListBox _list = new ListBox
	{
		Width = 420,
		Height = 320,
		IntegralHeight = false
	};

	private List<Weather.Place> _places = new List<Weather.Place>();

	public AddCityDialog()
	{
		Text = "添加城市";
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = (MinimizeBox = false);
		StartPosition = FormStartPosition.CenterParent;
		AutoSize = true;
		AutoSizeMode = AutoSizeMode.GrowAndShrink;
		Font = new Font(UiFont.Name, 9f);
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			FlowDirection = FlowDirection.TopDown,
			AutoSize = true,
			Padding = new Padding(10),
			WrapContents = false
		};
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button go = new Button
		{
			Text = "搜索",
			AutoSize = true
		};
		flowLayoutPanel2.Controls.AddRange(new Control[2] { _q, go });
		Label status = new Label
		{
			AutoSize = true,
			ForeColor = Color.DimGray
		};
		FlowLayoutPanel flowLayoutPanel3 = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false
		};
		Button ok = new Button
		{
			Text = "添加",
			AutoSize = true,
			Enabled = false
		};
		Button button = new Button
		{
			Text = "取消",
			AutoSize = true,
			DialogResult = DialogResult.Cancel
		};
		flowLayoutPanel3.Controls.AddRange(new Control[2] { ok, button });
		flowLayoutPanel.Controls.AddRange(new Control[4] { flowLayoutPanel2, _list, status, flowLayoutPanel3 });
		Controls.Add(flowLayoutPanel);
		AcceptButton = go;
		CancelButton = button;
		go.Click += async (object? _, EventArgs _) =>
		{
			go.Enabled = false;
			status.Text = "搜索中…";
			_list.Items.Clear();
			try
			{
				List<Weather.Place> places = await Weather.SearchAsync(_q.Text.Trim());
				_places = places;
			}
			catch (Exception ex)
			{
				_places = new List<Weather.Place>();
				status.Text = "搜索失败：" + ex.Message;
			}
			_list.BeginUpdate();
			foreach (Weather.Place place2 in _places)
			{
				_list.Items.Add(string.IsNullOrWhiteSpace(place2.Detail) ? place2.Name : (place2.Name + "  —  " + place2.Detail));
			}
			_list.EndUpdate();
			if (_places.Count > 0)
			{
				_list.SelectedIndex = 0;
				status.Text = $"找到 {_places.Count} 个，选中后点“添加”（双击也可以）";
			}
			else if (status.Text == "搜索中…")
			{
				status.Text = "没有找到，换个写法试试";
			}
			go.Enabled = true;
		};
		_list.SelectedIndexChanged += (object? _, EventArgs _) =>
		{
			ok.Enabled = _list.SelectedIndex >= 0;
		};
		_list.DoubleClick += (object? _, EventArgs _) =>
		{
			ok.PerformClick();
		};
		ok.Click += (object? _, EventArgs _) =>
		{
			int selectedIndex = _list.SelectedIndex;
			if (selectedIndex >= 0 && selectedIndex < _places.Count)
			{
				Weather.Place place = _places[selectedIndex];
				Result = new SavedCity
				{
					Name = place.Name,
					Lat = place.Lat,
					Lon = place.Lon
				};
				DialogResult = DialogResult.OK;
				Close();
			}
		};
	}
}
