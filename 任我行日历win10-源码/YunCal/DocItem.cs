using System;

namespace YunCal;

public class DocItem
{
	public static readonly string[] Kinds = new string[14]
	{
		"身份证", "驾照", "护照", "港澳通行证", "台湾通行证", "社保卡", "车险", "车辆年检", "驾照审验", "保修",
		"会员续费", "域名/订阅", "合同", "其他"
	};

	public string Id { get; set; } = Guid.NewGuid().ToString("N");

	public string Name { get; set; } = "";

	public string Kind { get; set; } = "身份证";

	public string Expire { get; set; } = "";

	public string Aheads { get; set; } = "";

	public string Note { get; set; } = "";

	public DateTime? ExpireDate
	{
		get
		{
			if (!DateTime.TryParse(Expire, out var result))
			{
				return null;
			}
			return result.Date;
		}
	}
}
