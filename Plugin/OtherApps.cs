using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>Tenement: residents, rent and upgrades, read from the game's tenement controller.</summary>
	internal static class TenementApp
	{
		internal static void Draw()
		{
			var tc = TenementController.instance;
			if (tc == null || tc.apartments == null) { Ui.Muted("No tenement data right now. Open this at home or after visiting your tenement."); return; }
			int oc = 0; float rm = 0f; int rented = 0;
			Ui.H("Apartments");
			foreach (var a in tc.apartments.OrderBy(x => x.apartmentNumber))
			{
				string who = "empty";
				if (a.resident != null && a.resident.resident != null && a.resident.resident.ID > 0)
				{
					who = a.resident.resident.name; rented++;
					oc += a.resident.incomeOc; rm += a.resident.incomeRm;
				}
				string state = a.underConstruction ? " · under construction" : a.evictionStarted ? " · eviction in " + Hours(a.evictionSecondsLeft) : a.moveStarted ? " · moving in, " + Hours(a.moveSecondsLeft) : "";
				GUILayout.BeginHorizontal(Ui.sBox);
				GUILayout.Label("<b>Apt " + a.apartmentNumber + "</b>  floor " + a.apartmentFloor + " · " + ApartmentKind(a), Ui.sText, GUILayout.Width(330));
				GUILayout.Label(who + state, Ui.sSmall, GUILayout.Width(330));
				if (a.resident != null && a.resident.resident != null && a.resident.resident.ID > 0)
					GUILayout.Label(OSNetPlugin.Price(a.resident.incomeOc, a.resident.incomeRm) + " rent", Ui.sSmall);
				GUILayout.EndHorizontal();
			}
			Ui.H("Totals");
			Ui.P(rented + " of " + tc.apartments.Count + " apartments rented · rent per period " + OSNetPlugin.Price(oc, rm));
			int up = tc.currentUpgradeProgresses != null ? tc.currentUpgradeProgresses.Count : 0;
			Ui.P(up + " upgrade" + (up == 1 ? "" : "s") + " in progress" + (tc.currentContractor != null ? " · a contractor is working" : ""));
			try
			{
				var g = tc.powerMain;
				if (g != null) Ui.P("Main power: " + (g.IsOn ? "on" : "<color=#f07368>off</color>") + (g.Flickering ? " · flickering" : ""));
			}
			catch (Exception) { }
		}

		// a.type is a Unity ScriptableObject, and its ToString() gives "name (TenementApartmentType)" (the asset has no name).
		// What we want is its size: Small, Medium, Large or Shop.
		private static string ApartmentKind(TenementApartment a) { return a.type != null ? a.type.size.ToString() : "?"; }

		private static string Hours(int sec) { return (sec / 3600f).ToString("0.#", CultureInfo.InvariantCulture) + " h"; }
	}

	/// <summary>Shortcuts to other mods: Fast Travel, Loot Map, Bank Inventory.</summary>
	internal static class Links
	{
		// Draw() runs several times per frame, so everything it asks about other mods is looked up once and remembered.
		// All plugins are already loaded when OS/Net can be opened, so "not found" can be remembered too.

		// Finds a loaded plugin's MonoBehaviour by its type's namespace or name (case-insensitive).
		private static object Plugin(string part)
		{
			object found;
			if (cache.TryGetValue(part, out found)) return found;
			try
			{
				// FindObjectsOfTypeAll (not FindObjectsOfType): BepInEx keeps its plugin objects hidden, and the plain version skips those.
				foreach (var mb in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
				{
					if (mb == null) continue;
					var t = mb.GetType();
					if (!typeof(BepInEx.Unity.Mono.BaseUnityPlugin).IsAssignableFrom(t)) continue;
					string n = (t.FullName ?? "").Replace(" ", "");
					if (n.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) { found = mb; break; }
				}
			}
			catch (Exception) { }
			cache[part] = found;
			return found;
		}

		private static readonly Dictionary<string, object> cache = new Dictionary<string, object>();

		// AccessTools.TypeByName goes through every type of every loaded assembly, which is far too slow to repeat while drawing.
		private static Type fastTravel; private static bool fastTravelSearched;
		private static Type FastTravel
		{
			get
			{
				if (!fastTravelSearched) { fastTravelSearched = true; fastTravel = AccessTools.TypeByName("FastTravelMod.TravelWindow"); }
				return fastTravel;
			}
		}

		internal static bool HasBankInventory { get { return Plugin("bankinventory") != null; } }
		internal static bool HasFastTravel { get { return FastTravel != null; } }
		internal static bool HasLootMap { get { return Plugin("lootmap") != null; } }

		internal static void OpenItemBank()
		{
			var p = Plugin("bankinventory");
			var m = p != null ? AccessTools.Method(p.GetType(), "TryOpenBank") : null;
			Ui.Close();
			if (m == null) { OSNetPlugin.Notify("OS/Net", "Bank Inventory isn't installed."); return; }
			try { m.Invoke(p, null); } catch (Exception e) { OSNetPlugin.Warn("Item bank: " + e.Message); }
		}

		internal static void OpenFastTravel()
		{
			var t = FastTravel;
			var m = t != null ? AccessTools.Method(t, "Toggle") : null;
			Ui.Close();
			if (m == null) { OSNetPlugin.Notify("OS/Net", "Fast Travel isn't installed."); return; }
			try { m.Invoke(null, null); } catch (Exception e) { OSNetPlugin.Warn("Fast Travel: " + e.Message); }
		}

		internal static void Draw()
		{
			Ui.H("Travel");
			if (HasFastTravel) { if (Ui.B("Open Fast Travel (book a trip)", 300)) Ui.Do(OpenFastTravel); }
			else Ui.Muted("Install the Fast Travel mod to book trips from here.");
			Ui.H("Loot Map");
			if (HasLootMap) Ui.P("Close OS/Net and press the Loot Map key (F6 by default) to search where to find anything. Its website opens the same data in your browser.");
			else Ui.Muted("Install the Loot Map mod for an in-game map of loot, shops and workstations.");
			Ui.H("Item bank");
			if (HasBankInventory) { if (Ui.B("Open the item bank (Bank Inventory)", 300)) Ui.Do(OpenItemBank); }
			else Ui.Muted("Install the Bank Inventory mod to reach your item bank from here.");
		}
	}

	/// <summary>System: device, Computers skill and what it unlocks, and cleaning a virus.</summary>
	internal static class SystemApp
	{
		internal static void Draw()
		{
			var d = Device.Current;
			Ui.H("Device");
			Ui.P(d != null ? d.name + " · tier " + d.tier + (d.IsPhone ? " (phone: some apps need a computer)" : "") : "unknown");
			Ui.H("Computers skill: " + OSNetPlugin.Skill.ToString("0.00", CultureInfo.InvariantCulture));
			Ui.Muted("Every action in OS/Net trains it a little (up to " + OSNetPlugin.XpDailyCap.Value.ToString("0.##", CultureInfo.InvariantCulture) + " a day). Playing games in the Internet Cafe trains it too.");
			Line(0, "O-Market, Bank, Mail, Jobs, News on any device");
			Line(OSNetPlugin.TraderAllShopsLevel.Value, "Trader shows every shop's offer");
			Line(OSNetPlugin.FeeCutLevel.Value, "Lower O-Market fees and faster delivery; spot scam mail");
			Line(OSNetPlugin.StockInfoLevel.Value, "Stock price history");
			Line(OSNetPlugin.DarkWebLevel.Value, "??? (from a computer)");
			Line(OSNetPlugin.InsiderLevel.Value, "Insider stock news; best remote sale rates");
			Ui.H("Security");
			var s = State.D;
			if (!s.infected) { Ui.P("<color=#8cd97f>No threats found.</color>"); return; }
			Ui.P("<color=#f07368>Infected.</color> Apps load slowly and O-Market payments cost 10% more.");
			GUILayout.BeginHorizontal();
			bool canSelf = OSNetPlugin.Level >= 5;
			GUI.enabled = canSelf;
			if (Ui.B(canSelf ? "Clean it yourself" : "Clean it yourself (Computers 5)", 260)) Ui.Do(() => { s.infected = false; OSNetPlugin.GainXp(5f); Ui.Toast("Cleaned. That took a while, but you learned something."); });
			GUI.enabled = true;
			int parts = 18020; // placeholder id, replaced below by Electronic Parts lookup
			if (Ui.B("Use Electronic Parts", 200)) Ui.Do(() =>
			{
				int id = ElectronicPartsId();
				if (id <= 0 || !Inventory.instance.CheckForItem(id, 1f)) { Ui.Toast("You need Electronic Parts."); return; }
				Inventory.instance.RemoveItems(id, 1f); s.infected = false; Ui.Toast("Swapped the infected parts out. Clean.");
			});
			if (Ui.B("Pay a repair shop 150 OC (remote)", 280)) Ui.Do(() => { if (OSNetPlugin.Pay(150, 0f, "the repair")) { s.infected = false; Ui.Toast("The repair shop cleaned it remotely."); } });
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();
		}

		private static int ElectronicPartsId()
		{
			try
			{
				foreach (var v in Data.Vendors)
					foreach (var kv in v.Stock()) if (kv.Key.Title == "Electronic Parts") return kv.Key.ID;
			}
			catch (Exception) { }
			return -1;
		}

		private static void Line(int lvl, string what)
		{
			bool ok = OSNetPlugin.Level >= lvl;
			GUILayout.Label((ok ? "<color=#8cd97f>✓</color> " : "<color=#8a8577>·</color> ") + "Level " + lvl + ": " + what, ok ? Ui.sSmall : Ui.sMuted);
		}
	}
}
