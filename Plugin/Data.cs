using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace OSNetMod
{
	/// <summary>One shop of the game, from osnet-data.json (made from the Loot Map's game data).</summary>
	internal class Vendor
	{
		public string n;           // name
		public string p;           // place
		public string o;           // owner
		public string t;           // the game's stock list (StorageSpawnCategory)
		public List<int> i;        // fixed items it sells
		public List<string> f;     // furniture it sells (titles)
		public float sm = 1f;      // what it pays you, x base value
		public float bm = 1f;      // what it charges, x base value
		public List<string> ba;    // what it buys: categories, or _item_<title>
		public List<string> bf;    // categories it never buys
		public int b, sr, br, rm, mk;
		public List<List<int>> h;  // opening hours per weekday

		[JsonIgnore] public string Label { get { return string.IsNullOrEmpty(o) || o == n ? n + " · " + p : n + " (" + o + ") · " + p; } }
		[JsonIgnore] public bool SellsItems { get { return (i != null && i.Count > 0) || !string.IsNullOrEmpty(t); } }
		[JsonIgnore] public bool SellsFurniture { get { return f != null && f.Count > 0; } }
		[JsonIgnore] public bool Buys { get { return b == 1 && ba != null && ba.Count > 0; } }
		[JsonIgnore] public Money.Currency PayIn { get { return (rm == 1 || br == 1) ? Money.Currency.RM : Money.Currency.OC; } }
		[JsonIgnore] public Money.Currency PaysIn { get { return sr == 1 ? Money.Currency.RM : Money.Currency.OC; } }

		private List<KeyValuePair<Item, bool>> stock;   // item, rare

		// What the shop can stock: its fixed list plus its stock list (common and rare).
		internal List<KeyValuePair<Item, bool>> Stock()
		{
			if (stock != null) return stock;
			var list = new List<KeyValuePair<Item, bool>>();
			var seen = new HashSet<int>();
			try
			{
				if (i != null) foreach (int id in i) { var it = Data.Item(id); if (it != null && id > 1 && seen.Add(id)) list.Add(new KeyValuePair<Item, bool>(it, false)); }
				if (!string.IsNullOrEmpty(t) && StorageSpawnCategoryDatabase.instance != null)
				{
					var cat = StorageSpawnCategoryDatabase.instance.FetchStorageSpawnCategory(t);
					if (cat != null)
					{
						if (cat.ItemCommon != null) foreach (int id in cat.ItemCommon) { var it = Data.Item(id); if (it != null && id > 1 && seen.Add(id)) list.Add(new KeyValuePair<Item, bool>(it, false)); }
						if (cat.ItemRare != null) foreach (int id in cat.ItemRare) { var it = Data.Item(id); if (it != null && id > 1 && seen.Add(id)) list.Add(new KeyValuePair<Item, bool>(it, true)); }
					}
				}
			}
			catch (Exception e) { OSNetPlugin.Warn("Stock of " + n + ": " + e.Message); }
			list.Sort((a, b2) => string.Compare(a.Key.Title, b2.Key.Title, StringComparison.OrdinalIgnoreCase));
			if (list.Count > 0) stock = list;
			return list;
		}

		// The shop's category lists as arrays, built once (the game's check takes arrays).
		[JsonIgnore] private string[] allowedArr, forbiddenArr;

		// Would this shop buy the item? We ask the game's own rule (the one a shop's slots use), so it also looks at what the item
		// holds: with the stack's meta, a Fancy Glass Bottle full of Mushroom Brandy counts as alcohol, not only as a bottle.
		// Rule: a forbidden category always says no; otherwise the item, its categories or the liquid inside must be in the allowed list.
		internal bool WouldBuy(Item it, object[] meta = null)
		{
			if (!Buys || it == null) return false;
			if (allowedArr == null) { allowedArr = ba.ToArray(); forbiddenArr = bf != null ? bf.ToArray() : new string[0]; }
			try { return SlotController.CheckIfInAllowedCategoy(it, allowedArr, forbiddenArr, meta); }
			catch (Exception) { return false; }
		}

		internal bool OpenNow()
		{
			if (h == null || h.Count < 7) return true;
			try
			{
				int dow = TimeOfDayAzure.instance.GetDayOfWeek();
				var oh = h[Mathf.Clamp(dow, 0, 6)];
				if (oh[0] == 0 && oh[1] == 0) return false;
				float hr = State.Hour;
				return hr >= oh[0] && hr < oh[1];
			}
			catch (Exception) { return true; }
		}
	}

	internal static class Data
	{
		internal static List<Vendor> Vendors = new List<Vendor>();
		internal static Dictionary<string, int[]> FurniturePrice = new Dictionary<string, int[]>();
		internal static Dictionary<string, string> FurnitureCat = new Dictionary<string, string>();

		private class File0 { public int version; public List<Vendor> vendors; public Dictionary<string, object[]> furniture; }

		internal static void Load(string path)
		{
			try
			{
				if (!File.Exists(path)) { OSNetPlugin.Warn("osnet-data.json not found next to the DLL: O-Market and Trader will be empty."); return; }
				var f = JsonConvert.DeserializeObject<File0>(File.ReadAllText(path));
				Vendors = f.vendors ?? new List<Vendor>();
				if (f.furniture != null)
					foreach (var kv in f.furniture)
					{
						FurniturePrice[kv.Key] = new[] { Convert.ToInt32(kv.Value[0]), Convert.ToInt32(kv.Value[1]) };
						FurnitureCat[kv.Key] = kv.Value.Length > 2 ? Convert.ToString(kv.Value[2]) : "";
					}
			}
			catch (Exception e) { OSNetPlugin.Warn("Data: " + e.Message); }
		}

		internal static Item Item(int id)
		{
			try { return ItemDatabase.instance != null ? ItemDatabase.instance.FetchItemByID(id) : null; } catch (Exception) { return null; }
		}

		// A shop's price for one of an item, in the shop's currency.
		internal static float BuyPrice(Vendor v, Item it, object[] meta = null)
		{
			try { return Trade.GetItemPrice(it, -1, meta ?? it.CloneMeta(), v.PayIn, v.bm); } catch (Exception) { return it.BaseValue * v.bm; }
		}

		// What a shop pays for an item stack's single unit, in the shop's currency.
		internal static float SellPrice(Vendor v, ItemStack st)
		{
			try { return Trade.GetItemPrice(st.itemReference.Item, st.ownerId, st.Meta, v.PaysIn, v.sm, 0.5f); } catch (Exception) { return 0f; }
		}

		// ---- furniture, found by title among the game's assets (loaded only when ordered) ----
		private static Dictionary<string, string> furnitureKeys;

		internal static Furniture FindFurniture(string title)
		{
			try
			{
				foreach (Furniture f in Resources.FindObjectsOfTypeAll<Furniture>())
					if (f != null && f.title == title) return f;
				if (furnitureKeys == null)
				{
					furnitureKeys = new Dictionary<string, string>();
					foreach (var loc in Addressables.ResourceLocators)
						foreach (object k in loc.Keys)
						{
							string s = k as string;
							if (s == null || !s.EndsWith(".asset") || s.IndexOf("/Furniture/", StringComparison.OrdinalIgnoreCase) < 0) continue;
							string nm = Path.GetFileNameWithoutExtension(s);
							if (!furnitureKeys.ContainsKey(nm)) furnitureKeys[nm] = s;
						}
				}
				string key;
				if (furnitureKeys.TryGetValue(title, out key))
				{
					var so = Addressables.LoadAssetAsync<ScriptableObject>(key).WaitForCompletion() as Furniture;
					if (so != null && so.title == title) return so;
					if (so != null) return so;
				}
				// the file name can differ from the title: look through the furniture assets once more by title
				foreach (var kv in furnitureKeys)
				{
					if (kv.Key.IndexOf(title, StringComparison.OrdinalIgnoreCase) < 0) continue;
					var so = Addressables.LoadAssetAsync<ScriptableObject>(kv.Value).WaitForCompletion() as Furniture;
					if (so != null && so.title == title) return so;
				}
			}
			catch (Exception e) { OSNetPlugin.Warn("Furniture " + title + ": " + e.Message); }
			return null;
		}
	}
}
