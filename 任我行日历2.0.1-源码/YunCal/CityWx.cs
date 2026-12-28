using System;
using System.Collections.Generic;
using System.Linq;

namespace YunCal;

public class CityWx
{
	public string Name = "";

	public double Lat;

	public double Lon;

	public bool Ok;

	public bool Loading;

	public bool IsMain;

	public double Temp = -999.0;

	public double Feels = -999.0;

	public double Humidity = -1.0;

	public double Wind = -1.0;

	public double WindDir = -1.0;

	public double UvMax = -1.0;

	public double Uv = -1.0;

	public int Code;

	public int Aqi = -1;

	public bool CodeGuess;

	public string Source = "";

	public string Station = "";

	public string StationCode = "";

	public string PageUrl = "";

	public DateTime ObsTime;

	public List<WeatherDay> Days = new List<WeatherDay>();

	public List<WeatherDay> Past = new List<WeatherDay>();

	public DateTime Updated;

	public string Error = "";

	public WeatherDay? DayOf(DateTime d)
	{
		d = d.Date;
		return ((d < DateTime.Today) ? Past : Days).FirstOrDefault((WeatherDay x) => x.Date.Date == d);
	}
}
