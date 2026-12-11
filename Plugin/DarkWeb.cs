using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>The dark web (Computers 7+, not from a phone): buy what shops won't sell, fence stolen goods. Every deal can be traced.</summary>
	internal static class DarkWeb
	{
		internal const string MailPrefix = "Unmarked parcel";
		// item id, price factor (x base value, paid in RM)
		private static readonly int[][] Goods =
		{
			new[] { 4, 30 }, new[] { 19690, 20 }, new[] { 19030, 25 }, new[] { 140010, 18 }, new[] { 140020, 18 }, new[] { 140030, 18 },
			new[] { 15800, 20 }, new[] { 15360, 18 }, new[] { 13860, 25 }, new[] { 18090, 22 }, new[] { 16420, 22 }, new[] { 35140, 30 }, new[] { 15250, 22 }, new[] { 17110, 18 },
		};

		internal static float TraceChance
		{
			get
			{
				float c = OSNetPlugin.DarkWebTraceChance.Value * Mathf.Clamp(1f - (OSNetPlugin.Level - OSNetPlugin.DarkWebLevel.Value) * 0.2f, 0.3f, 1f);
				return Mathf.Clamp01(c + (State.D != null ? State.D.trace : 0f));
			}
		}

		internal static void Draw()
		{
			Ui.P("<color=#b07cff>Welcome, anonymous.</color> No questions asked. Paid in RM, delivered in an unmarked parcel.");
			Ui.Muted("Chance this deal is traced: " + Mathf.RoundToInt(TraceChance * 100f) + "% (falls with your Computers level; rises if you deal a lot, cools down each day). A traced deal is a fraud crime.");
			Ui.H("Market");
			foreach (var g in Goods)
			{
				var it = Data.Item(g[0]); if (it == null) continue;
				float rm = Mathf.Max(0.5f, Mathf.Round(it.BaseValue * g[1] / 10f) / 10f);
				GUILayout.BeginHorizontal(Ui.sBox);
				GUILayout.Label(it.Title, Ui.sText, GUILayout.Width(360));
				GUILayout.FlexibleSpace();
				if (Ui.B("Buy for " + OSNetPlugin.Price(0, rm), 170)) { var i2 = it; float r = rm; Ui.Do(() => Buy(i2, r)); }
				GUILayout.EndHorizontal();
			}
			Ui.H("Fence stolen goods");
			var stolen = Inventory.instance.GetStolenItems();
			if (stolen.Count == 0) Ui.Muted("You carry nothing stolen.");
			foreach (var st in stolen)
			{
				Item it = st.itemReference.Item;
				int oc = Mathf.FloorToInt(it.BaseValue * 0.6f * st.itemAmount);
				GUILayout.BeginHorizontal(Ui.sBox);
				GUILayout.Label(it.Title + " ×" + st.itemAmount, Ui.sText, GUILayout.Width(360));
				GUILayout.FlexibleSpace();
				if (Ui.B("Fence for " + oc + " OC", 170)) { var s = st; int o = oc; Ui.Do(() => Fence(s, o)); }
				GUILayout.EndHorizontal();
			}
		}

		private static void Buy(Item it, float rm)
		{
			if (!OSNetPlugin.Pay(0, rm, it.Title)) return;
			try
			{
				var mail = new MailController.ItemMail { mailName = MailPrefix + ": " + it.Title, item = new ItemReference(it), amount = 1, meta = it.CloneMeta() };
				MailController.instance.SendMail(mail, MailController.Target.Player, new TimeAndDay { hours = 6 + UnityEngine.Random.Range(0, 12) });
			}
			catch (Exception e) { Money.instance.AddMoney(rm, Money.Currency.RM); OSNetPlugin.Warn("Dark web: " + e.Message); Ui.Toast("The seller vanished. Your RM came back."); return; }
			Risk("buying " + it.Title);
			Ui.Toast("Paid. An unmarked parcel will be in your mailbox within a day.");
		}

		private static void Fence(ItemStack st, int oc)
		{
			if (st == null || st.itemAmount <= 0) return;
			Item it = st.itemReference.Item;
			Inventory.instance.RemoveItems(it.ID, st.itemAmount, false, st.ownerId, true);
			Money.instance.AddMoney(oc, Money.Currency.OC);
			Risk("fencing " + it.Title);
			Ui.Toast("Sold " + it.Title + " for " + oc + " OC. A courier picked it up.");
		}

		private static void Risk(string what)
		{
			OSNetPlugin.GainXp(3f);
			float chance = TraceChance;
			State.D.trace = Mathf.Min(0.5f, State.D.trace + 0.05f);
			if (UnityEngine.Random.value < chance)
			{
				try { Crime.instance.CommitCrime(null, 2, Crime.CrimeType.Fraud); } catch (Exception e) { OSNetPlugin.Warn("Crime: " + e.Message); }
				OSNetPlugin.Notify("OS/Net", "Your connection was traced while " + what + ". The police know.");
			}
		}
	}
}
