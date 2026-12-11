using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>Shroomekko News: daily headlines. Business news sets tomorrow's stock moves; the rest is flavour.</summary>
	internal static class NewsFeed
	{
		private static readonly string[][] Up =
		{
			new[] { "{0} lands a big city contract", "Sources say {1} signed a deal that could double its orders." },
			new[] { "{0} reports record sales", "Queues outside every outlet. Analysts expect the shares to climb." },
			new[] { "New permit for {0}", "The council approved {1}'s expansion plans this morning." },
			new[] { "Rumour: {0} to be bought", "A buyer from outside Stalburg is said to be interested in {1}." },
		};
		private static readonly string[][] Down =
		{
			new[] { "Scandal at {0}", "Police were seen carrying boxes out of {1}'s offices." },
			new[] { "{0} recalls a product", "Customers report 'strange glowing' in a recent batch from {1}." },
			new[] { "Strike threatens {0}", "Workers at {1} say they will walk out unless pay goes up." },
			new[] { "{0} misses targets", "{1} sold far less than promised this month." },
		};
		private static readonly string[][] Flavour =
		{
			new[] { "Rats spotted in the metro again", "The Stalburg metro says the rats are 'under control'. Commuters disagree." },
			new[] { "Mysterious red lights in empty flats", "Residents report small red glows in abandoned apartments. Experts shrug." },
			new[] { "Sauna fan breaks loyly record", "A Bazaar regular stayed in at 110°C for an hour. Doctors are not impressed." },
			new[] { "Moonshine still explodes in Murju", "Nobody hurt, but the neighbours' washing is ruined." },
            new[] { "Ratfighting arena sets new betting record", "Rosario Rootto says it's 'a good time to own a fast rat'." },
			new[] { "Lost cat found living in the sewers", "The cat is fine. The sewer workers are less fine." },
			new[] { "Council promises new elevator 'soon'", "Tenement residents have heard that before." },
		};

		internal static void Daily(int day)
		{
			var d = State.D;
			var rng = new System.Random(day * 31337 + 1);
			d.news.RemoveAll(n => n.day < day - 2);
			var picks = Stocks.All.OrderBy(c => rng.Next()).Take(2 + rng.Next(2)).ToList();
			foreach (var c in picks)
			{
				bool up = rng.NextDouble() < 0.5;
				float size = 0.03f + (float)rng.NextDouble() * 0.09f;
				d.tomorrow[c.sym] = up ? size : -size;
				var t = (up ? Up : Down)[rng.Next(4)];
				d.news.Add(new News { day = day, stock = c.sym, title = string.Format(t[0], c.name), body = string.Format(t[1], c.name, c.name) + (size > 0.08f ? "" : " (unconfirmed)") });
			}
			var f = Flavour[rng.Next(Flavour.Length)];
			d.news.Add(new News { day = day, title = f[0], body = f[1] });
		}

		internal static void Draw()
		{
			var d = State.D;
			bool insider = OSNetPlugin.Level >= OSNetPlugin.InsiderLevel.Value;
			foreach (var n in d.news.OrderByDescending(x => x.day))
			{
				GUILayout.BeginVertical(Ui.sBox);
				GUILayout.Label("<b>" + n.title + "</b>  <size=11><color=#8a8577>day " + n.day + (n.stock != null ? " · " + n.stock : "") + "</color></size>", Ui.sText);
				Ui.P(n.body);
				float b;
				if (insider && n.stock != null && n.day == State.Day && d.tomorrow.TryGetValue(n.stock, out b))
					GUILayout.Label("Insider: " + n.stock + " " + (b >= 0 ? "+" : "") + (b * 100f).ToString("0", CultureInfo.InvariantCulture) + "% tomorrow (before the usual swings)", b >= 0 ? Ui.sGood : Ui.sBad);
				GUILayout.EndVertical();
			}
			if (!insider) Ui.Muted("Computers " + OSNetPlugin.InsiderLevel.Value + ": insider notes on how much tomorrow's prices move.");
		}
	}
}
