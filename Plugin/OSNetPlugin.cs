using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.Mono;
using BepInEx.Unity.Mono.Configuration;
using HarmonyLib;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>
	/// OS/Net: an in-game operating system. Open it at a computer (Old Computer, PC, Laptop, Gaming PC...), on a phone or
	/// tablet you carry, or in the Internet Cafe. Apps: O-Market (remote orders), Trader (remote selling), Bank, Mail,
	/// Stalburg Exchange (stocks), Jobs, News, Tenement, Dark web and links to other mods. The game's Computers skill
	/// unlocks features and grows with use.
	/// </summary>
	[BepInPlugin("JuanBerta.Obenseuer.OSNet", "OS/Net", Version)]
	public class OSNetPlugin : BaseUnityPlugin
	{
		public const string Version = "0.2.4";
		internal static OSNetPlugin Instance;

		internal static ConfigEntry<KeyboardShortcut> OpenKey;
		internal static ConfigEntry<float> DeviceRange, CafePricePerHour, HoldSeconds;
		private static float heldSince = -1f; private static bool heldFired, tapForInventory;
		internal static ConfigEntry<float> RemoteOrderFee, RemoteSellRate, CourierFee, ExchangeFee;
		internal static ConfigEntry<float> XpPerAction, XpDailyCap;
		internal static ConfigEntry<int> DarkWebLevel, StockInfoLevel, TraderAllShopsLevel, FeeCutLevel, InsiderLevel;
		internal static ConfigEntry<float> DarkWebTraceChance, ScamMailChance, LoanInterest;
		internal static ConfigEntry<int> LoanDays;
		internal static ConfigEntry<bool> PhoneNeedsBattery, DesktopNeedsPower, Viruses;

		private void Awake()
		{
			Instance = this;
			OpenKey = Config.Bind("General", "OpenKey", new KeyboardShortcut(KeyCode.I), "Hold this key to open OS/Net at a computer, on a phone or tablet you carry, or in the Internet Cafe. Press it (or Esc) to close.");
			HoldSeconds = Config.Bind("General", "HoldSeconds", 0.6f, new ConfigDescription("How long to hold the key to open OS/Net.", new AcceptableValueRange<float>(0f, 3f)));
			DeviceRange = Config.Bind("General", "ComputerRange", 2.5f, new ConfigDescription("How close (meters) you must be to a computer.", new AcceptableValueRange<float>(1f, 6f)));
			CafePricePerHour = Config.Bind("General", "InternetCafePricePerHour", 20f, "OC per in-game hour of use at the Internet Cafe (paid when you open it, for one hour at a time).");
			PhoneNeedsBattery = Config.Bind("General", "PhoneNeedsBattery", true, "A phone or tablet with no charge left can't run OS/Net (recharge it in a Charger).");
			DesktopNeedsPower = Config.Bind("General", "DesktopNeedsPower", true, "A computer without power can't run OS/Net.");
			Viruses = Config.Bind("General", "Viruses", true, "Opening a scam mail's attachment can infect your system.");
			RemoteOrderFee = Config.Bind("Fees", "RemoteOrderFee", 0.35f, "Ordering through O-Market costs this much more than the shop price (0.35 = +35%). Falls with the Computers skill.");
			RemoteSellRate = Config.Bind("Fees", "RemoteSellRate", 0.75f, "Selling through the Trader app pays this share of what the shop would pay in person. Rises with the Computers skill.");
			CourierFee = Config.Bind("Fees", "CourierFee", 10f, "OC per remote sale (the courier who picks the goods up).");
			ExchangeFee = Config.Bind("Fees", "ExchangeFee", 0.05f, "Fee on OC/RM exchange in the Bank app (0.05 = 5%).");
			LoanInterest = Config.Bind("Bank", "LoanInterest", 0.15f, "Interest on a loan (0.15 = pay back 15% more).");
			LoanDays = Config.Bind("Bank", "LoanDays", 7, "Days to pay a loan back. It arrives as one of the game's invoices.");
			XpPerAction = Config.Bind("Skill", "ComputersXpPerAction", 0.02f, "Computers skill gained per action in OS/Net (0.02 = 1/50 of a level).");
			XpDailyCap = Config.Bind("Skill", "ComputersXpDailyCap", 0.25f, "Most Computers skill OS/Net can give per in-game day.");
			TraderAllShopsLevel = Config.Bind("Unlocks", "TraderAllShopsLevel", 3, "Computers level to see every shop in the Trader app (below it: shops in the area you are in).");
			FeeCutLevel = Config.Bind("Unlocks", "FeeCutLevel", 5, "Computers level where O-Market fees and delivery time drop.");
			StockInfoLevel = Config.Bind("Unlocks", "StockHistoryLevel", 5, "Computers level to see stock price history.");
			DarkWebLevel = Config.Bind("Unlocks", "DarkWebLevel", 7, "Computers level to reach the dark web.");
			InsiderLevel = Config.Bind("Unlocks", "InsiderNewsLevel", 10, "Computers level for insider news (tomorrow's stock moves, a day early).");
			DarkWebTraceChance = Config.Bind("Risk", "DarkWebTraceChance", 0.25f, "Chance a dark web deal is traced to you at Computers level 7 (falls with level). Traced = a fraud crime.");
			ScamMailChance = Config.Bind("Risk", "ScamMailChance", 0.35f, "Chance of a scam mail each day.");

			Data.Load(Path.Combine(Path.GetDirectoryName(Info.Location), "osnet-data.json"));
			var h = new Harmony("JuanBerta.Obenseuer.OSNet");
			h.PatchAll(typeof(BlockBool));
			h.PatchAll(typeof(BlockAxis));
			h.PatchAll(typeof(InventoryKeyGuard));
			Logger.LogInfo("OS/Net " + Version + " loaded (" + Data.Vendors.Count + " shops).");
		}

		internal static void Log(string s) { if (Instance != null) Instance.Logger.LogInfo(s); }
		internal static void Warn(string s) { if (Instance != null) Instance.Logger.LogWarning(s); }

		internal static void Notify(string title, string text)
		{
			try { if (Notifications.instance != null) Notifications.instance.CreateNotification(title, text); } catch (Exception) { }
		}

		private void Update()
		{
			try
			{
				if (!InGame()) { if (Ui.Open) Ui.Close(); return; }
				State.Tick();
				if (Ui.Open)
				{
					if (Input.GetKeyDown(KeyCode.Escape) || (OpenKey.Value.IsDown() && !Ui.Typing)) { Ui.Close(); heldSince = Time.realtimeSinceStartup; heldFired = true; return; }
					Device.Recheck();
					return;
				}
				// hold the key to open; a short tap still opens the inventory (on release), see InventoryKeyGuard
				if (OpenKey.Value.IsPressed())
				{
					if (heldSince < 0f) { heldSince = Time.realtimeSinceStartup; heldFired = false; tapForInventory = InventoryKeyGuard.SharesInventoryKey() && !InventoryKeyGuard.MenuVisible(); }
					else if (!heldFired && Time.realtimeSinceStartup - heldSince >= HoldSeconds.Value) { heldFired = true; tapForInventory = false; TryOpen(); }
				}
				else
				{
					if (heldSince >= 0f && !heldFired && tapForInventory) InventoryKeyGuard.OpenInventory();
					heldSince = -1f; tapForInventory = false;
				}
			}
			catch (Exception e) { Warn("Update: " + e.Message); }
		}

		private void OnGUI() { Ui.Draw(); }
		private void LateUpdate() { Ui.LateTick(); }
		private void OnApplicationQuit() { State.Save(); }

		internal static bool InGame()
		{
			try { return PlayerStats.instance != null && PlayerLocator.instance != null && Money.instance != null && Inventory.instance != null; }
			catch (Exception) { return false; }
		}

		private static void TryOpen()
		{
			string why;
			var dev = Device.Find(out why);
			if (dev == null) { Notify("OS/Net", why); return; }
			State.EnsureLoaded();
			Ui.Show(dev);
		}

		// ---- money helpers ----
		internal static int OC { get { try { return Money.instance.OCMoneyAmount; } catch (Exception) { return 0; } } }
		internal static float RM { get { try { return Money.instance.RMoneyAmount; } catch (Exception) { return 0f; } } }

		internal static bool Pay(int oc, float rm, string what)
		{
			if ((oc > 0 && !Money.instance.CheckMoney(oc, Money.Currency.OC)) || (rm > 0f && !Money.instance.CheckMoney(rm, Money.Currency.RM)))
			{
				Ui.Toast("Not enough money for " + what + ": " + Price(oc, rm) + ".");
				return false;
			}
			if (oc > 0) Money.instance.RemoveMoney(oc, Money.Currency.OC);
			if (rm > 0f) Money.instance.RemoveMoney(rm, Money.Currency.RM);
			return true;
		}

		internal static string Price(int oc, float rm)
		{
			var parts = new List<string>();
			if (oc > 0) parts.Add(oc.ToString("N0", CultureInfo.InvariantCulture) + " OC");
			if (rm > 0f) parts.Add(rm.ToString("0.00", CultureInfo.InvariantCulture) + " RM");
			return parts.Count == 0 ? "free" : string.Join(" + ", parts.ToArray());
		}

		// ---- the Computers skill ----
		internal static float Skill
		{
			get
			{
				try
				{
					// The real value with its progress (e.g. 3.28), the same one the Character screen shows.
					// The game's "with effects" value drops the progress and a small penalty can turn level 3 into 2.997,
					// so it only counts when it is higher (a temporary mushroom boost).
					float trained = 0f;
					foreach (var sk in PlayerStats.instance.Skills)
						if (sk != null && sk.Type == PlayerStats.PlayerSkillType.Computers) trained = sk.Skill;
					return Mathf.Max(trained, PlayerStats.instance.GetSkillWithEffects(PlayerStats.PlayerSkillType.Computers));
				}
				catch (Exception) { return 0f; }
			}
		}
		internal static int Level { get { return Mathf.FloorToInt(Skill); } }

		internal static void GainXp(float mult = 1f)
		{
			try
			{
				var s = State.D;
				if (s == null) return;
				if (s.xpDay != State.Day) { s.xpDay = State.Day; s.xpToday = 0f; }
				float left = XpDailyCap.Value - s.xpToday;
				float amt = Mathf.Min(left, XpPerAction.Value * mult);
				if (amt <= 0f) return;
				s.xpToday += amt;
				PlayerStats.instance.IncreaseSkill(PlayerStats.PlayerSkillType.Computers, amt, false);
			}
			catch (Exception) { }
		}
	}
}
