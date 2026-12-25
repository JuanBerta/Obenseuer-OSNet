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
			if (Ui.B("← All shops", 110)) { shop = null; search = listSearch; return; }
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

		// One row of the shop list. sells = the matching things it sells (null when nothing but the shop's name matched).
		private struct ShopHit { public Vendor v; public string sells; public bool byName; public bool onlyFurniture; }
		private static List<ShopHit> hits;
		private static string hitsFor;          // the search text "hits" was made for
		private static string listSearch = "";  // what was typed in the shop list, to restore it when going back

		private static bool Has(string text, string q) { return text != null && text.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0; }

		// Furniture also matches by its kind, so "storage" finds wine racks and chests. Used by the shop list and inside a shop.
		private static bool FurnitureMatches(string title, string q)
		{
			string cat;
			return Has(title, q) || (Data.FurnitureCat.TryGetValue(title, out cat) && Has(cat, q));
		}

		private static string Some(List<string> found)
		{
			return string.Join(", ", found.Take(4).ToArray()) + (found.Count > 4 ? "  +" + (found.Count - 4) + " more" : "");
		}

		// Going through every shop's stock is too slow to repeat on each GUI pass, so it is done only when the text changes.
		private static List<ShopHit> FindShops(string q)
		{
			if (hits != null && hitsFor == q) return hits;
			hitsFor = q;
			hits = new List<ShopHit>();
			foreach (var v in Data.Vendors.Where(v => v.SellsItems || v.SellsFurniture).OrderBy(v => v.p).ThenBy(v => v.n))
			{
				bool byName = q.Length == 0 || Has(v.Label, q);
				var items = new List<string>();
				var furniture = new List<string>();
				if (q.Length >= 2)   // one letter would match nearly everything
				{
					if (v.SellsItems) items.AddRange(v.Stock().Where(kv => Has(kv.Key.Title, q)).Select(kv => kv.Key.Title));
					if (v.SellsFurniture) furniture.AddRange(v.f.Where(t => FurnitureMatches(t, q) && Data.FurniturePrice.ContainsKey(t)).Distinct());
				}
				if (!byName && items.Count == 0 && furniture.Count == 0) continue;
				// Items and furniture get a line each, so a long item list can't push the furniture out of sight.
				var lines = new List<string>();
				if (items.Count > 0) lines.Add("Items: " + Some(items.Distinct().ToList()));
				if (furniture.Count > 0) lines.Add("Furniture: " + Some(furniture));
				string sells = lines.Count > 0 ? string.Join("\n", lines.ToArray()) : null;
				hits.Add(new ShopHit { v = v, sells = sells, byName = byName, onlyFurniture = items.Count == 0 && furniture.Count > 0 });
			}
			return hits;
		}

		private static void ShopList()
		{
			Ui.P("Pick a shop, or search for a shop or for something you want to buy. Full stock lists, not just what's on the shelf today.");
			search = Ui.Search(search);
			var list = FindShops(search.Trim());
			if (list.Count == 0) Ui.Muted("No shop matches that, by name or by what it sells.");
			foreach (var h in list)
			{
				var v = h.v;
				GUILayout.BeginHorizontal(Ui.sBox);
				GUILayout.BeginVertical();
				GUILayout.Label(v.Label + (v.SellsFurniture ? "  <color=#d9a441>furniture</color>" : ""), Ui.sText);
				if (h.sells != null) GUILayout.Label(h.sells, Ui.sMuted);
				GUILayout.EndVertical();
				GUILayout.FlexibleSpace();
				if (Ui.B("Open", 80))
				{
					shop = v; listSearch = search;
					// Found by what it sells: open it already filtered to those things. Found by name: show everything.
					bool keep = !h.byName;
					search = keep ? search.Trim() : "";
					furnitureTab = !v.SellsItems || (keep && h.onlyFurniture);
					OSNetPlugin.GainXp();
				}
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
				if (search.Length > 0 && !FurnitureMatches(title, search.Trim())) continue;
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
