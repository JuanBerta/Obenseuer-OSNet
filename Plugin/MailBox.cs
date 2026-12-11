using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>Mail: order notices, loan letters, job offers, daily mail, and scams (some carry a virus).</summary>
	internal static class MailBox
	{
		private static int openId = -1;

		internal static void Add(string from, string subject, string body, string kind, int amount = 0)
		{
			var d = State.D; if (d == null) return;
			d.mail.Insert(0, new Mail { id = State.NextId(), day = State.Day, from = from, subject = subject, body = body, kind = kind, amountOC = amount });
			if (d.mail.Count > 60) d.mail.RemoveRange(60, d.mail.Count - 60);
		}

		private static readonly string[][] Scams =
		{
			new[] { "Stalburg Lottery Office", "You won 25 000 OC!", "Congratulations! To release your prize, a small handling fee of {0} OC is needed. Pay now and the prize is yours." },
			new[] { "Prince Teodor of Livonia", "A private business offer", "Dear friend, I need to move my fortune out of Livonia. Send {0} OC for the paperwork and I will share 40% with you." },
			new[] { "OS Mining Services Payroll", "Unclaimed wages", "Our records show unpaid wages for you. Confirm your account by paying the {0} OC processing fee. Open the attached form." },
			new[] { "Skeida Pharmacy", "Cheap Antidepressants – 90% off", "No prescription needed! Pay {0} OC now and a box arrives tomorrow. See the attached catalogue." },
			new[] { "Obenseuer Power Company", "FINAL NOTICE: power cut tomorrow", "Your tenement is about to lose power. Pay the overdue {0} OC today. Details in the attachment." },
		};

		private static readonly string[][] Daily0 =
		{
			new[] { "Tenement Board", "Reminder: keep the stairwell clear", "Bikes, bottles and sleeping neighbours in the stairwell will be removed." },
			new[] { "Shroomekko", "This week's mushroom tips", "Green mushrooms like it damp and dark. Never eat anything glowing. Probably." },
			new[] { "Stalburg Exchange", "Your weekly market digest", "Check the Exchange app for today's prices and the news behind them." },
			new[] { "Rob-In Build and Repair", "Need an upgrade?", "Our contractors fix walls, kitchens and power. Ask at the tenement." },
			new[] { "Mom", "Are you eating properly?", "Call me sometime. And wash your clothes." },
		};

		internal static void Daily(int day, bool first)
		{
			var d = State.D;
			var rng = new System.Random(day * 7919 + 13);
			if (first) Add("OS/Net", "Welcome to OS/Net", "Your system is set up. Apps unlock as your Computers skill grows (System app). Watch out for scams: nobody gives away free money.", "info");
			if (rng.NextDouble() < 0.5) { var m = Daily0[rng.Next(Daily0.Length)]; Add(m[0], m[1], m[2], "info"); }
			if (rng.NextDouble() < OSNetPlugin.ScamMailChance.Value)
			{
				var s = Scams[rng.Next(Scams.Length)];
				int amount = 50 + rng.Next(10) * 25;
				Add(s[0], s[1], string.Format(s[2], amount), "scam", amount);
			}
		}

		internal static void Draw()
		{
			var d = State.D;
			OrdersOnTheWay();
			Ui.H("Inbox");
			if (d.mail.Count == 0) { Ui.Muted("No mail."); return; }
			bool spot = OSNetPlugin.Level >= 5;
			foreach (var m in d.mail.ToList())
			{
				GUILayout.BeginVertical(Ui.sBox);
				GUILayout.BeginHorizontal();
				string tag = spot && m.kind == "scam" ? "  <color=#e07a5f>[likely scam]</color>" : "";
				GUILayout.Label((m.read ? "" : "<b>● </b>") + "<b>" + m.subject + "</b>" + tag + "\n<size=11>" + m.from + " · day " + m.day + "</size>", Ui.sText, GUILayout.Width(640));
				GUILayout.FlexibleSpace();
				if (Ui.B(openId == m.id ? "Close" : "Read", 70)) { openId = openId == m.id ? -1 : m.id; m.read = true; OSNetPlugin.GainXp(0.5f); }
				if (Ui.B("Delete", 70)) { d.mail.Remove(m); if (openId == m.id) openId = -1; }
				GUILayout.EndHorizontal();
				if (openId == m.id)
				{
					Ui.P(m.body);
					if (m.kind == "scam" && !m.acted)
					{
						GUILayout.BeginHorizontal();
						if (Ui.B("Pay " + m.amountOC + " OC", 140)) { var mm = m; Ui.Do(() => FallFor(mm, false)); }
						if (Ui.B("Open attachment", 150)) { var mm = m; Ui.Do(() => FallFor(mm, true)); }
						if (Ui.B("Report as scam", 140)) { m.acted = true; d.mail.Remove(m); OSNetPlugin.GainXp(2f); Ui.Toast("Reported. Good catch."); }
						GUILayout.FlexibleSpace();
						GUILayout.EndHorizontal();
					}
				}
				GUILayout.EndVertical();
			}
		}

		private static void FallFor(Mail m, bool attachment)
		{
			m.acted = true;
			if (!attachment)
			{
				if (OSNetPlugin.Pay(m.amountOC, 0f, "the payment")) Ui.Toast("Payment sent. Nothing ever arrives...");
				return;
			}
			if (OSNetPlugin.Viruses.Value && UnityEngine.Random.value < Mathf.Clamp(0.9f - OSNetPlugin.Level * 0.08f, 0.1f, 0.9f))
			{
				State.D.infected = true;
				Ui.Toast("The attachment won't open... and the system slows to a crawl. Infected!");
				OSNetPlugin.Notify("OS/Net", "Your system is infected. Clean it in the System app.");
			}
			else Ui.Toast("The attachment is a blank page. Lucky.");
		}

		// The game's own mail queue: O-Market and Special Orders parcels on the way.
		private static void OrdersOnTheWay()
		{
			var lines = new List<string>();
			try
			{
				var mc = MailController.instance;
				if (mc != null)
					foreach (var kv in mc.unprocessedMail)
					{
						var m = kv.Key;
						if (m == null || m.mailName == null) continue;
						if (!m.mailName.StartsWith(Market.MailPrefix) && !m.mailName.StartsWith("Special order") && !m.mailName.StartsWith(DarkWeb.MailPrefix)) continue;
						int min = kv.Value != null ? kv.Value.remainingInSeconds / 60 : 0;
						lines.Add(m.mailName + "  ·  in " + (min >= 60 ? (min / 60) + " h " + (min % 60) + " min" : min + " min"));
					}
			}
			catch (Exception) { }
			if (lines.Count == 0) return;
			Ui.H("On the way");
			foreach (var l in lines) Ui.Muted(l);
		}
	}
}
