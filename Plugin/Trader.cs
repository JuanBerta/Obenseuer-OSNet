using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>Trader: what every shop pays for what you carry, and selling from home through a courier.</summary>
	internal static class Trader
	{
		private static string search = "";
		private static int openId = -1;

		internal static float Rate
		{
			get
			{
				float r = OSNetPlugin.RemoteSellRate.Value;
				r += Mathf.Clamp(OSNetPlugin.Level, 0, 10) * 0.015f;   // +15% of the shop price at level 10
				return Mathf.Clamp01(r);
			}
		}

		internal static void Draw()
		{
			bool all = OSNetPlugin.Level >= OSNetPlugin.TraderAllShopsLevel.Value;
			Ui.P("Remote sales pay " + Mathf.RoundToInt(Rate * 100f) + "% of the shop's price, minus a " + Mathf.RoundToInt(OSNetPlugin.CourierFee.Value) + " OC courier fee per sale. Walking there still pays more.");
			if (!all) Ui.Muted("Computers " + OSNetPlugin.TraderAllShopsLevel.Value + ": see every shop's offer (now: the best 3).");
			search = Ui.Search(search);
			var stacks = Inventory.instance.GetPlayerItems().Where(s => s != null && s.itemAmount > 0 && s.itemReference != null && s.itemReference.Item != null).ToList();
			if (stacks.Count == 0) { Ui.Muted("You carry nothing to sell."); return; }
			// The name the game shows for the stack, with what it holds: "Mushroom Brandy in a Fancy Glass Bottle", not just "Fancy Glass Bottle".
			foreach (var st in stacks.OrderBy(s => FullName(s)))
			{
				Item it = st.itemReference.Item;
				string title = FullName(st);
				if (search.Length > 0 && title.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
				// st.Meta is passed so the shop's rule can see the liquid inside (a bottle of brandy is sold to shops that buy alcohol).
				var offers = Data.Vendors.Where(v => v.WouldBuy(it, st.Meta) && st.ownerId <= 1).Select(v => new { v, p = Data.SellPrice(v, st) }).Where(o => o.p > 0f).OrderByDescending(o => o.v.PaysIn == Money.Currency.RM ? o.p * 10f : o.p).ToList();
				GUILayout.BeginVertical(Ui.sBox);
				GUILayout.BeginHorizontal();
				GUILayout.Label(title + " ×" + st.itemAmount + (st.ownerId > 1 ? "  <color=#e07a5f>stolen</color>" : ""), Ui.sText, GUILayout.Width(360));
				if (offers.Count == 0) GUILayout.Label("No shop buys this.", Ui.sMuted);
				else
				{
					var best = offers[0];
					GUILayout.Label("Best: " + Show(best.v, best.p) + " at " + best.v.n, Ui.sSmall);
					GUILayout.FlexibleSpace();
					if (Ui.B(openId == st.GetHashCode() ? "Hide" : "Offers", 80)) openId = openId == st.GetHashCode() ? -1 : st.GetHashCode();
				}
				GUILayout.EndHorizontal();
				if (openId == st.GetHashCode())
				{
					foreach (var o in offers.Take(all ? 50 : 3))
					{
						GUILayout.BeginHorizontal();
						GUILayout.Label(o.v.Label + (o.v.OpenNow() ? "" : "  <color=#8a8577>(closed now)</color>"), Ui.sSmall, GUILayout.Width(430));
						GUILayout.Label("in person " + Show(o.v, o.p) + " each", Ui.sMuted, GUILayout.Width(170));
						float remote = o.p * Rate * st.itemAmount;
						if (Ui.B("Sell all remotely: " + Show(o.v, remote), 230)) { var s = st; var v = o.v; Ui.Do(() => Sell(v, s)); }
						GUILayout.EndHorizontal();
					}
				}
				GUILayout.EndVertical();
			}
		}

		// The game's own title for a stack (Item.GetItemTitle with the stack's meta). Falls back to the base item name.
		private static string FullName(ItemStack st)
		{
			try { return st.itemReference.Item.GetItemTitle(st.Meta); }
			catch (Exception) { return st.itemReference.Item.Title; }
		}

		private static string Show(Vendor v, float p)
		{
			return v.PaysIn == Money.Currency.RM ? OSNetPlugin.Price(0, Mathf.Round(p * 100f) / 100f) : OSNetPlugin.Price(Mathf.FloorToInt(p), 0f);
		}

		private static void Sell(Vendor v, ItemStack st)
		{
			if (st == null || st.itemAmount <= 0) return;
			int fee = Mathf.RoundToInt(OSNetPlugin.CourierFee.Value);
			if (fee > 0 && !Money.instance.CheckMoney(fee, Money.Currency.OC)) { Ui.Toast("You need " + fee + " OC for the courier."); return; }
			Item it = st.itemReference.Item;
			string title = FullName(st);
			int n = st.itemAmount;
			float each = Data.SellPrice(v, st) * Rate;
			float total = each * n;
			// Take away exactly the stack that was listed. The old way removed items by item id, which could take bottles from
			// another stack of the same bottle (for example an empty one) while paying for the brandy one.
			SlotController sc = Inventory.instance.GetSlotControllerByStack(st);
			if (sc == null || sc.itemStack != st) { Ui.Toast("That item is not in your inventory any more."); return; }
			sc.RemoveItem();
			if (v.PaysIn == Money.Currency.RM) Money.instance.AddMoney(Mathf.Round(total * 100f) / 100f, Money.Currency.RM);
			else Money.instance.AddMoney(Mathf.FloorToInt(total), Money.Currency.OC);
			if (fee > 0) Money.instance.RemoveMoney(fee, Money.Currency.OC);
			Stocks.NoteSale(it, v.PaysIn == Money.Currency.RM ? total * 10f : total);
			OSNetPlugin.GainXp(2f);
			Ui.Toast("Sold " + title + " ×" + n + " to " + v.n + " for " + Show(v, total) + " (courier " + fee + " OC).");
		}
	}
}
