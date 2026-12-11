using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OSNetMod
{
	/// <summary>What OS/Net runs on. The device sets the tier: which apps run, how fast they load, and what they need.</summary>
	internal class Device
	{
		internal enum Kind { OldComputer, Computer, GamingPC, Phone, OldPhone, Cafe }

		internal Kind kind;
		internal string name;
		internal int tier;                 // 0 old phone, 1 old computer / phone, 2 computer / cafe, 3 gaming pc
		internal Component furniture;      // the placed computer, if any
		internal int itemId;               // the phone or tablet, if any
		internal Vector3 at;               // where the player stood when it was opened

		internal bool IsDesktop { get { return kind == Kind.OldComputer || kind == Kind.Computer || kind == Kind.GamingPC; } }
		internal bool IsPhone { get { return kind == Kind.Phone || kind == Kind.OldPhone; } }

		// Loading delay per app (seconds of real time), by tier.
		internal float LoadSeconds { get { return tier <= 0 ? 1.6f : tier == 1 ? 1.0f : tier == 2 ? 0.35f : 0.1f; } }

		private static readonly string[][] Desktops =
		{
			new[] { "Old Computer", "0" }, new[] { "Old Computer 2", "0" },
			new[] { "Laptop", "1" }, new[] { "PC", "1" }, new[] { "All-in-One PC", "1" }, new[] { "Gaming PC", "2" },
		};

		internal static Device Current;

		internal static Device Find(out string why)
		{
			why = null;
			Vector3 p = PlayerLocator.instance.transform.position;
			// 1. a computer next to you
			Device best = null; float bd = OSNetPlugin.DeviceRange.Value;
			try
			{
				foreach (FurniturePlaceable f in UnityEngine.Object.FindObjectsByType<FurniturePlaceable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
				{
					if (f == null || f.furniture == null) continue;
					string t = f.furniture.title;
					int kindIdx = -1;
					for (int i = 0; i < Desktops.Length; i++) if (Desktops[i][0] == t) { kindIdx = int.Parse(Desktops[i][1]); break; }
					if (kindIdx < 0) continue;
					float d = Vector3.Distance(p, f.transform.position);
					if (d > bd) continue;
					bd = d;
					best = new Device { kind = kindIdx == 0 ? Kind.OldComputer : kindIdx == 1 ? Kind.Computer : Kind.GamingPC, name = t, tier = kindIdx + 1, furniture = f, at = p };
				}
			}
			catch (Exception e) { OSNetPlugin.Warn("Device search: " + e.Message); }
			if (best != null)
			{
				if (OSNetPlugin.DesktopNeedsPower.Value && !HasPower(best.furniture)) { why = "The " + best.name + " has no power."; return null; }
				return Current = best;
			}
			// 2. the Internet Cafe
			string scene = SceneManager.GetActiveScene().name ?? "";
			if (scene.IndexOf("Internet Cafe", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				int price = Mathf.RoundToInt(OSNetPlugin.CafePricePerHour.Value);
				var s = State.D;
				float now = State.AbsHours;
				if (s == null || now >= s.cafePaidUntil)
				{
					if (!OSNetPlugin.Pay(price, 0f, "an hour at the Internet Cafe")) { why = "An hour at the Internet Cafe costs " + price + " OC."; return null; }
					State.EnsureLoaded();
					State.D.cafePaidUntil = now + 1f;
					OSNetPlugin.Notify("Internet Cafe", "Paid " + price + " OC for an hour online.");
				}
				return Current = new Device { kind = Kind.Cafe, name = "Internet Cafe terminal", tier = 2, at = p };
			}
			// 3. a phone or tablet you carry
			int[][] phones = { new[] { 19080, 2 }, new[] { 19090, 1 }, new[] { 19150, 0 } };   // Tablet, Mobile Phone, Old Mobile Phone
			foreach (var ph in phones)
			{
				try
				{
					if (!Inventory.instance.CheckForItem(ph[0], 1f)) continue;
					if (OSNetPlugin.PhoneNeedsBattery.Value && !Charged(ph[0])) { why = "Your " + Name(ph[0]) + " is out of battery. Recharge it in a Charger."; continue; }
					return Current = new Device { kind = ph[1] == 0 ? Kind.OldPhone : Kind.Phone, name = Name(ph[0]), tier = ph[1], itemId = ph[0], at = p };
				}
				catch (Exception) { }
			}
			if (why == null) why = "You need a computer nearby (Old Computer, PC, Laptop, Gaming PC...), a phone or tablet, or the Internet Cafe.";
			return null;
		}

		internal static string Name(int id)
		{
			try { var it = ItemDatabase.instance.FetchItemByID(id); return it != null ? it.Title : "phone"; } catch (Exception) { return "phone"; }
		}

		private static bool Charged(int id)
		{
			try
			{
				ItemStack st = Inventory.instance.FindItem(id);
				if (st == null) return false;
				var ammo = ItemMetaUtilities.GetMetaOfType<OS.Items.ItemAmmodata>(st.Meta);
				return ammo == null || ammo.ammo > 0f;
			}
			catch (Exception) { return true; }
		}

		private static bool HasPower(Component f)
		{
			try
			{
				var l = f.GetComponentInChildren<PowerGridListener>(true);
				return l == null || l.On;
			}
			catch (Exception) { return true; }
		}

		// Walking away from a computer (or the phone's battery running out) closes OS/Net.
		internal static void Recheck()
		{
			var d = Current;
			if (d == null) return;
			try
			{
				Vector3 p = PlayerLocator.instance.transform.position;
				if (d.furniture != null && Vector3.Distance(p, d.furniture.transform.position) > OSNetPlugin.DeviceRange.Value + 1.5f) { Ui.Close(); return; }
				if (d.furniture != null && OSNetPlugin.DesktopNeedsPower.Value && !HasPower(d.furniture)) { Ui.Close(); OSNetPlugin.Notify("OS/Net", "Power cut. The " + d.name + " shut down."); return; }
				if (d.kind == Kind.Cafe && State.D != null && State.AbsHours >= State.D.cafePaidUntil) { Ui.Close(); OSNetPlugin.Notify("Internet Cafe", "Your hour is up."); }
			}
			catch (Exception) { }
		}
	}
}
