using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>O-Market: order items and furniture from any shop's stock list, delivered by the game's mail.</summary>
	internal static class Market
	{
		private static Vendor shop;
		private static string search = "";
		private static bool furnitureTab;
		private static readonly Dictionary<string, int> amounts = new Dictionary<string, int>();
		internal const string MailPrefix = "O-Market";

		internal static float Fee
		{
			get
			{
				float f = OSNetPlugin.RemoteOrderFee.Value;
				if (OSNetPlugin.Level >= OSNetPlugin.FeeCutLevel.Value) f *= 0.6f;
				if (OSNetPlugin.Level >= 10) f *= 0.7f;
				if (State.D != null && State.D.infected) f += 0.1f;   // the malware skims a little off every payment
				return f;
			}
		}

		internal static float Days(bool rare)
		{
			float d = 1.5f + (rare ? 1.5f : 0f);
			if (OSNetPlugin.Level >= OSNetPlugin.FeeCutLevel.Value) d *= 0.6f;
			return d;
		}

		internal static void Draw()
		{
			if (shop == null) { ShopList(); return; }
			GUILayout.BeginHorizontal();
			if (Ui.B("← All shops", 110)) { shop = null; search = ""; return; }
			GUILayout.Label("<b>" + shop.Label + "</b>", Ui.sText);
			GUILayout.EndHorizontal();
			Ui.Muted("Shop price + " + Mathf.RoundToInt(Fee * 100f) + "% O-Market fee. Arrives in your mailbox (furniture too)." + (OSNetPlugin.Level < OSNetPlugin.FeeCutLevel.Value ? " Computers " + OSNetPlugin.FeeCutLevel.Value + " lowers the fee and the wait." : ""));
			if (shop.SellsItems && shop.SellsFurniture)
			{
				GUILayout.BeginHorizontal();
				if (Ui.B(furnitureTab ? "Items" : "<b>Items</b>", 100)) furnitureTab = false;
				if (Ui.B(furnitureTab ? "<b>Furniture</b>" : "Furniture", 100)) furnitureTab = true;
				GUILayout.FlexibleSpace();
				GUILayout.EndHorizontal();
			}
			else furnitureTab = shop.SellsFurniture;
			search = Ui.Search(search);
			if (furnitureTab) FurnitureList(); else ItemList();
		}

		private static void ShopList()
		{
			Ui.P("Pick a shop. Every shop's full stock list, not just what's on the shelf today.");
			search = Ui.Search(search);
			foreach (var v in Data.Vendors.Where(v => v.SellsItems || v.SellsFurniture).OrderBy(v => v.p).ThenBy(v => v.n))
			{
				if (search.Length > 0 && v.Label.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
				GUILayout.BeginHorizontal(Ui.sBox);
				GUILayout.Label(v.Label + (v.SellsFurniture ? "  <color=#d9a441>furniture</color>" : ""), Ui.sText);
				GUILayout.FlexibleSpace();
				if (Ui.B("Open", 80)) { shop = v; search = ""; furnitureTab = !v.SellsItems; OSNetPlugin.GainXp(); }
				GUILayout.EndHorizontal();
			}
		}

		private static void ItemList()
		{
			var st = shop.Stock();
			if (st.Count == 0) { Ui.Muted("This shop's stock list isn't loaded yet. Visit the area once, or try again later."); return; }
			foreach (var kv in st)
			{
				Item it = kv.Key;
				if (search.Length > 0 && it.Title.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
				float each = Data.BuyPrice(shop, it) * (1f + Fee);
				GUILayout.BeginHorizontal(Ui.sBox);
				GUILayout.Label(it.Title + (kv.Value ? "  <color=#b07cff>rare</color>" : ""), Ui.sText, GUILayout.Width(330));
				GUILayout.Label(Cost(each, 1), Ui.sSmall, GUILayout.Width(120));
				string key = shop.n + "|" + it.ID;
				int a; amounts.TryGetValue(key, out a); if (a < 1) a = 1;
				a = Ui.Amount(a, 99); amounts[key] = a;
				if (Ui.B("Order " + Cost(each, a), 190)) { Item ci = it; int ca = a; bool rare = kv.Value; Vendor v = shop; float e = each; Ui.Do(() => OrderItem(v, ci, ca, e, rare)); }
				GUILayout.EndHorizontal();
			}
		}

		private static void FurnitureList()
		{
			foreach (string title in shop.f)
			{
				if (search.Length > 0 && title.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
				int[] pr; if (!Data.FurniturePrice.TryGetValue(title, out pr)) continue;
				int oc = Mathf.CeilToInt(pr[0] * (1f + Fee)); float rm = pr[1] > 0 ? Mathf.Round(pr[1] * (1f + Fee) * 10f) / 10f : 0f;
				GUILayout.BeginHorizontal(Ui.sBox);
				string cat; Data.FurnitureCat.TryGetValue(title, out cat);
				GUILayout.Label(title + "  <size=11><color=#8a8577>" + cat + "</color></size>", Ui.sText, GUILayout.Width(380));
				GUILayout.FlexibleSpace();
				if (Ui.B("Order " + OSNetPlugin.Price(oc, rm), 200)) { string t = title; Vendor v = shop; Ui.Do(() => OrderFurniture(v, t, oc, rm)); }
				GUILayout.EndHorizontal();
			}
		}

		private static string Cost(float each, int n)
		{
			return shop.PayIn == Money.Currency.RM ? OSNetPlugin.Price(0, Mathf.Round(each * n * 100f) / 100f) : OSNetPlugin.Price(Mathf.CeilToInt(each * n), 0f);
		}

		private static TimeAndDay Delay(float days)
		{
			days = Mathf.Max(0.05f, days + UnityEngine.Random.Range(-0.25f, 0.25f));
			return new TimeAndDay { hours = Mathf.Floor(days * 24f), minutes = Mathf.Round((days * 24f - Mathf.Floor(days * 24f)) * 60f) };
		}

		private static void OrderItem(Vendor v, Item it, int amount, float each, bool rare)
		{
			int oc = 0; float rm = 0f;
			if (v.PayIn == Money.Currency.RM) rm = Mathf.Round(each * amount * 100f) / 100f; else oc = Mathf.CeilToInt(each * amount);
			if (!OSNetPlugin.Pay(oc, rm, it.Title)) return;
			string what = amount > 1 ? it.Title + " x" + amount : it.Title;
			try
			{
				var mail = new MailController.ItemMail { mailName = MailPrefix + ": " + what + " (from " + v.n + ")", item = new ItemReference(it), amount = amount, meta = it.CloneMeta() };
				MailController.instance.SendMail(mail, MailController.Target.Player, Delay(Days(rare)));
			}
			catch (Exception e)
			{
				if (oc > 0) Money.instance.AddMoney(oc, Money.Currency.OC); if (rm > 0f) Money.instance.AddMoney(rm, Money.Currency.RM);
				OSNetPlugin.Warn("Order: " + e.Message); Ui.Toast("The order didn't go through. You weren't charged."); return;
			}
			Confirm(what, v, OSNetPlugin.Price(oc, rm), Days(rare));
		}

		private static void OrderFurniture(Vendor v, string title, int oc, float rm)
		{
			Furniture f = Data.FindFurniture(title);
			if (f == null) { Ui.Toast("O-Market can't find " + title + " right now. Try ordering it at the shop."); return; }
			if (!OSNetPlugin.Pay(oc, rm, title)) return;
			try
			{
				var mail = new MailController.FurnitureMail { mailName = MailPrefix + ": " + title + " (from " + v.n + ")", furniture = f };
				MailController.instance.SendMail(mail, MailController.Target.Player, Delay(Days(false)));
			}
			catch (Exception e)
			{
				if (oc > 0) Money.instance.AddMoney(oc, Money.Currency.OC); if (rm > 0f) Money.instance.AddMoney(rm, Money.Currency.RM);
				OSNetPlugin.Warn("Order: " + e.Message); Ui.Toast("The order didn't go through. You weren't charged."); return;
			}
			Confirm(title, v, OSNetPlugin.Price(oc, rm), Days(false));
		}

		private static void Confirm(string what, Vendor v, string price, float days)
		{
			OSNetPlugin.GainXp(2f);
			Ui.Toast("Ordered " + what + " for " + price + ". Arrives in about " + Mathf.RoundToInt(days * 24f) + " h.");
			MailBox.Add("O-Market", "Order confirmed: " + what, "Thank you for ordering from " + v.n + " through O-Market.\nPaid: " + price + "\nDelivery: your mailbox, in about " + Mathf.RoundToInt(days * 24f) + " hours.", "order");
		}
	}
}
