using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>Stalburg Exchange: shares of the city's companies. Prices move once a day with the news and your own trading.</summary>
	internal static class Stocks
	{
		internal class Company { public string sym, name, sector; public float start, vol, dividend; }

		internal static readonly List<Company> All = new List<Company>
		{
			new Company { sym = "OSMO", name = "Osmo Olut Brewery", sector = "Alcohol", start = 120f, vol = 0.04f, dividend = 0.02f },
			new Company { sym = "MOCA", name = "Moca-Cola Stolland", sector = "Drinks", start = 85f, vol = 0.03f, dividend = 0.015f },
			new Company { sym = "OSMS", name = "OS Mining Services", sector = "Mining", start = 210f, vol = 0.06f, dividend = 0.01f },
			new Company { sym = "OSPC", name = "Open Sewer Power Company", sector = "Power", start = 160f, vol = 0.035f, dividend = 0.025f },
			new Company { sym = "SKEI", name = "Skeida Pharmacy", sector = "Medical", start = 140f, vol = 0.05f, dividend = 0.01f },
			new Company { sym = "ANKA", name = "Ankea Furniture", sector = "Furniture", start = 95f, vol = 0.035f, dividend = 0.015f },
			new Company { sym = "OIRN", name = "O-Iron Metalworks", sector = "Metal", start = 110f, vol = 0.05f, dividend = 0.01f },
			new Company { sym = "SHRM", name = "Shroomekko", sector = "Mushrooms", start = 40f, vol = 0.12f, dividend = 0f },
			new Company { sym = "STBK", name = "Stalburg Bank", sector = "Finance", start = 300f, vol = 0.02f, dividend = 0.03f },
		};

		private static string sel;
		private static readonly Dictionary<string, int> amounts = new Dictionary<string, int>();
		internal const float BrokerFee = 0.01f;

		internal static void Init()
		{
			var d = State.D;
			foreach (var c in All)
			{
				if (!d.price.ContainsKey(c.sym)) d.price[c.sym] = c.start;
				if (!d.history.ContainsKey(c.sym)) d.history[c.sym] = new List<float> { c.start };
			}
		}

		// Player sales push the sector's company down a little (a flood of moonshine is bad for Osmo Olut).
		internal static void NoteSale(Item it, float ocValue)
		{
			try
			{
				string sec = Sector(it);
				if (sec == null) return;
				float v; State.D.soldToday.TryGetValue(sec, out v);
				State.D.soldToday[sec] = v + ocValue;
			}
			catch (Exception) { }
		}

		private static string Sector(Item it)
		{
			if (it == null || it.Categories == null) return null;
			var c = it.Categories;
			if (c.Contains("Alcohol") || c.Contains("Alcohol Good") || c.Contains("Bottled Alcohol")) return "Alcohol";
			if (c.Contains("Ore") || c.Contains("Valuable")) return "Mining";
			if (c.Contains("Medical")) return "Medical";
			if (c.Contains("Mushrooms") || c.Contains("Mushrooms Green") || c.Contains("Mushroom Alcohol")) return "Mushrooms";
			if (c.Contains("Hardware") || c.Contains("Scrap")) return "Metal";
			if (c.Contains("Soft drink") || c.Contains("Drink")) return "Drinks";
			return null;
		}

		internal static void DailyTick(int day)
		{
			var d = State.D;
			var rng = new System.Random(day * 104729 + 7);
			foreach (var c in All)
			{
				float p = d.price[c.sym];
				float bias; d.tomorrow.TryGetValue(c.sym, out bias);
				float noise = (float)(rng.NextDouble() * 2 - 1) * c.vol;
				float sold; d.soldToday.TryGetValue(c.sector, out sold);
				float flood = -Mathf.Min(0.08f, sold / 50000f);
				float mean = (c.start - p) / c.start * 0.03f;   // drifts back toward its usual price
				p = Mathf.Max(1f, p * (1f + bias + noise + flood + mean));
				d.price[c.sym] = Mathf.Round(p * 100f) / 100f;
				var h = d.history[c.sym]; h.Add(d.price[c.sym]); if (h.Count > 30) h.RemoveAt(0);
				// a dividend every 7 days
				int n; d.shares.TryGetValue(c.sym, out n);
				if (day % 7 == 0 && n > 0 && c.dividend > 0f)
				{
					int pay = Mathf.FloorToInt(n * p * c.dividend);
					if (pay > 0) { Money.instance.AddMoney(pay, Money.Currency.OC); MailBox.Add("Stalburg Exchange", "Dividend: " + c.name, "You received " + pay + " OC for your " + n + " shares of " + c.sym + ".", "info"); }
				}
			}
			d.tomorrow.Clear();
		}

		internal static void Draw()
		{
			var d = State.D;
			bool hist = OSNetPlugin.Level >= OSNetPlugin.StockInfoLevel.Value;
			Ui.Muted("Prices change once a day. Read the news: it hints where they go next. Broker fee " + Mathf.RoundToInt(BrokerFee * 100f) + "%. Some companies pay a dividend every 7 days." + (hist ? "" : " Computers " + OSNetPlugin.StockInfoLevel.Value + ": price history."));
			float worth = 0f, cost = 0f;
			foreach (var c in All)
			{
				float p = d.price[c.sym]; var h = d.history[c.sym];
				float prev = h.Count >= 2 ? h[h.Count - 2] : p;
				float ch = prev > 0f ? (p - prev) / prev : 0f;
				int n; d.shares.TryGetValue(c.sym, out n);
				float paid; d.paid.TryGetValue(c.sym, out paid);
				worth += n * p; cost += paid;
				GUILayout.BeginVertical(Ui.sBox);
				GUILayout.BeginHorizontal();
				GUILayout.Label("<b>" + c.sym + "</b>  " + c.name + "  <size=11><color=#8a8577>" + c.sector + (c.dividend > 0f ? " · dividend " + (c.dividend * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%" : "") + "</color></size>", Ui.sText, GUILayout.Width(470));
				GUILayout.Label(p.ToString("0.00", CultureInfo.InvariantCulture) + " OC", Ui.sText, GUILayout.Width(110));
				GUILayout.Label((ch >= 0 ? "+" : "") + (ch * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%", ch >= 0 ? Ui.sGood : Ui.sBad, GUILayout.Width(70));
				GUILayout.Label(n > 0 ? "you own " + n : "", Ui.sSmall, GUILayout.Width(110));
				GUILayout.FlexibleSpace();
				if (Ui.B(sel == c.sym ? "Hide" : "Trade", 70)) sel = sel == c.sym ? null : c.sym;
				GUILayout.EndHorizontal();
				if (sel == c.sym)
				{
					if (hist) Ui.Muted("Last " + h.Count + " days: " + string.Join("  ", h.Select(x => x.ToString("0", CultureInfo.InvariantCulture)).ToArray()));
					if (n > 0) Ui.Muted("Average buy price " + (paid / n).ToString("0.00", CultureInfo.InvariantCulture) + " OC.");
					int a; amounts.TryGetValue(c.sym, out a); if (a < 1) a = 1;
					GUILayout.BeginHorizontal();
					int canBuy = Mathf.Max(1, Mathf.FloorToInt(OSNetPlugin.OC / (p * (1f + BrokerFee))));
					a = Ui.Amount(a, Mathf.Max(canBuy, n)); amounts[c.sym] = a;
					int buyCost = Mathf.CeilToInt(a * p * (1f + BrokerFee));
					if (Ui.B("Buy " + a + " for " + buyCost + " OC", 200)) { var cc = c; int aa = a; Ui.Do(() => Buy(cc, aa, buyCost)); }
					int sellN = Mathf.Min(a, n);
					int gets = Mathf.FloorToInt(sellN * p * (1f - BrokerFee));
					GUI.enabled = n > 0;
					if (Ui.B("Sell " + sellN + " for " + gets + " OC", 200)) { var cc = c; Ui.Do(() => Sell(cc, sellN, gets)); }
					GUI.enabled = true;
					GUILayout.FlexibleSpace();
					GUILayout.EndHorizontal();
				}
				GUILayout.EndVertical();
			}
			Ui.H("Your portfolio");
			Ui.P("Worth " + Mathf.RoundToInt(worth) + " OC · paid " + Mathf.RoundToInt(cost) + " OC · " + (worth >= cost ? "<color=#8cd97f>+" : "<color=#f07368>") + Mathf.RoundToInt(worth - cost) + " OC</color>");
		}

		private static void Buy(Company c, int n, int cost)
		{
			if (!OSNetPlugin.Pay(cost, 0f, "the shares")) return;
			var d = State.D;
			int have; d.shares.TryGetValue(c.sym, out have); d.shares[c.sym] = have + n;
			float paid; d.paid.TryGetValue(c.sym, out paid); d.paid[c.sym] = paid + cost;
			OSNetPlugin.GainXp(2f);
			Ui.Toast("Bought " + n + " " + c.sym + " for " + cost + " OC.");
		}

		private static void Sell(Company c, int n, int gets)
		{
			var d = State.D;
			int have; d.shares.TryGetValue(c.sym, out have);
			n = Mathf.Min(n, have); if (n <= 0) return;
			float paid; d.paid.TryGetValue(c.sym, out paid);
			d.paid[c.sym] = have > 0 ? paid * (have - n) / have : 0f;
			d.shares[c.sym] = have - n;
			Money.instance.AddMoney(gets, Money.Currency.OC);
			OSNetPlugin.GainXp(2f);
			Ui.Toast("Sold " + n + " " + c.sym + " for " + gets + " OC.");
		}
	}
}
