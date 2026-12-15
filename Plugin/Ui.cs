using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OSNetMod
{
	internal class App
	{
		public string id, title, blurb;
		public int minTier;        // device tier needed (0 = any, even an old phone)
		public int minLevel;       // Computers level needed
		public Action draw;
	}

	/// <summary>The desktop: icons, the open app, a taskbar with money, time and the Computers level.</summary>
	internal static class Ui
	{
		internal static bool Open;
		internal static bool Typing { get { return GUIUtility.keyboardControl != 0; } }
		private static App current;
		private static float loadUntil;
		private static string toast; private static float toastUntil;
		private static Vector2 scroll;
		private static CursorLockMode prevLock; private static bool prevVisible;
		private static UnityEngine.EventSystems.EventSystem pausedEvents;
		private static GameObject holder;
		private static Action pending;
		internal static GUIStyle sTitle, sText, sSmall, sBtn, sIcon, sBox, sGood, sBad, sMuted, sField;
		private static Texture2D texBg, texPanel, texBar, texAccent;

		internal static readonly List<App> Apps = new List<App>
		{
			new App { id = "market", title = "O-Market", blurb = "Order items and furniture from any shop. Delivered by mail.", minTier = 0, draw = Market.Draw },
			new App { id = "trader", title = "Trader", blurb = "Prices at every shop, and remote selling by courier.", minTier = 1, draw = Trader.Draw },
			new App { id = "bank", title = "Bank", blurb = "Balance, OC/RM exchange and loans.", minTier = 0, draw = Bank.Draw },
			new App { id = "mail", title = "Mail", blurb = "Order notices, bills, job offers... and scams.", minTier = 0, draw = MailBox.Draw },
			new App { id = "stocks", title = "Stalburg Exchange", blurb = "Buy and sell shares. Prices move with the news.", minTier = 1, draw = Stocks.Draw },
			new App { id = "jobs", title = "Job board", blurb = "Deliveries people pay for.", minTier = 0, draw = Jobs.Draw },
			new App { id = "news", title = "Shroomekko News", blurb = "Today's news, gossip and market tips.", minTier = 0, draw = NewsFeed.Draw },
			new App { id = "tenement", title = "Tenement", blurb = "Your residents, rent and upgrades.", minTier = 1, draw = TenementApp.Draw },
			new App { id = "links", title = "Shortcuts", blurb = "Fast Travel, Loot Map and the item bank.", minTier = 0, draw = Links.Draw },
			new App { id = "darkweb", title = "???", blurb = "", minTier = 2, minLevel = -1, draw = DarkWeb.Draw },
			new App { id = "system", title = "System", blurb = "Device, skill and security.", minTier = 0, draw = SystemApp.Draw },
		};

		internal static void Show(Device d)
		{
			current = null; scroll = Vector2.zero;
			SetOpen(true);
			OSNetPlugin.GainXp(0.5f);
		}

		// Frame number until which the game's keys stay hidden after closing. Without it, the ESC that closes OS/Net is still
		// "pressed" in that same frame, and the game (which may run after us) reads it and opens its pause menu too.
		internal static int BlockKeysUntilFrame = -1;

		internal static void Close() { BlockKeysUntilFrame = Time.frameCount + 1; SetOpen(false); State.Save(); }

		internal static void Toast(string s) { toast = s; toastUntil = Time.realtimeSinceStartup + 4f; }

		// Run an action after the GUI pass (money and inventory changes outside OnGUI).
		internal static void Do(Action a) { pending = a; }

		internal static void LateTick()
		{
			if (pending == null) return;
			Action a = pending; pending = null;
			try { a(); } catch (Exception e) { OSNetPlugin.Warn("Action: " + e); Toast("Something went wrong: " + e.Message); }
		}

		private static void SetOpen(bool open)
		{
			if (open == Open) return;
			if (open)
			{
				prevLock = Cursor.lockState; prevVisible = Cursor.visible;
				try
				{
					pausedEvents = UnityEngine.EventSystems.EventSystem.current;
					if (pausedEvents != null && pausedEvents.enabled) pausedEvents.enabled = false; else pausedEvents = null;
				}
				catch (Exception) { pausedEvents = null; }
				try
				{
					if (holder == null) { holder = new GameObject("OSNet_Window"); UnityEngine.Object.DontDestroyOnLoad(holder); }
					if (GameController.instance != null) GameController.instance.ControlsDisabled(holder, true, true);
				}
				catch (Exception e) { OSNetPlugin.Warn("Controls: " + e.Message); }
			}
			else
			{
				try { if (pausedEvents != null) pausedEvents.enabled = true; } catch (Exception) { }
				pausedEvents = null;
				try { if (holder != null && GameController.instance != null) GameController.instance.ControlsEnabled(holder); } catch (Exception) { }
				Cursor.lockState = prevLock; Cursor.visible = prevVisible;
				GUI.FocusControl(null);
			}
			Open = open;
		}

		internal static bool Allowed(App a, out string why)
		{
			why = null;
			var d = Device.Current;
			int tier = d != null ? d.tier : 0;
			if (a.id == "darkweb")
			{
				if (OSNetPlugin.Level < OSNetPlugin.DarkWebLevel.Value) { why = "hidden"; return false; }
				if (d != null && d.IsPhone) { why = "Not from a phone."; return false; }
			}
			if (tier < a.minTier) { why = "Needs a better device (" + (a.minTier >= 2 ? "a PC, laptop or the Internet Cafe" : "a computer or a newer phone") + ")."; return false; }
			if (OSNetPlugin.Level < a.minLevel) { why = "Computers level " + a.minLevel + " needed."; return false; }
			if (State.D != null && State.D.infected && a.id != "system" && a.id != "mail" && UnityEngine.Random.value < 0.0f) { why = "Crashed."; return false; }
			return true;
		}

		private static void Styles()
		{
			if (sTitle != null) return;
			texBg = Tex(new Color(0.07f, 0.08f, 0.07f, 0.97f));
			texPanel = Tex(new Color(0.12f, 0.13f, 0.11f, 1f));
			texBar = Tex(new Color(0.16f, 0.13f, 0.06f, 1f));
			texAccent = Tex(new Color(0.85f, 0.56f, 0.02f, 1f));
			sTitle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.95f, 0.72f, 0.2f) } };
			sText = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = true, normal = { textColor = new Color(0.9f, 0.88f, 0.82f) } };
			sSmall = new GUIStyle(sText) { fontSize = 12 };
			sMuted = new GUIStyle(sSmall) { normal = { textColor = new Color(0.62f, 0.6f, 0.55f) } };
			sGood = new GUIStyle(sSmall) { normal = { textColor = new Color(0.55f, 0.85f, 0.5f) } };
			sBad = new GUIStyle(sSmall) { normal = { textColor = new Color(0.95f, 0.45f, 0.4f) } };
			sBtn = new GUIStyle(GUI.skin.button) { fontSize = 13, richText = true };
			sIcon = new GUIStyle(GUI.skin.button) { fontSize = 13, wordWrap = true, alignment = TextAnchor.MiddleCenter, richText = true };
			sBox = new GUIStyle(GUI.skin.box) { normal = { background = texPanel }, padding = new RectOffset(10, 10, 8, 8) };
			sField = new GUIStyle(GUI.skin.textField) { fontSize = 14 };
		}

		private static Texture2D Tex(Color c) { var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; t.SetPixel(0, 0, c); t.Apply(); return t; }

		internal static void Draw()
		{
			if (!Open) return;
			// ESC while a text field (the search box) has focus: IMGUI hands the key to the field first, so the Update check can miss it.
			// Look at the event before anything is drawn, use it up so nothing else reacts, and close.
			Event ev = Event.current;
			if (ev != null && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape)
			{
				ev.Use();
				GUIUtility.keyboardControl = 0;
				Do(Close);
				return;
			}
			Styles();
			Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
			float w = Mathf.Min(1100f, Screen.width - 80f), h = Mathf.Min(720f, Screen.height - 80f);
			var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
			GUI.DrawTexture(r, texBg);
			GUILayout.BeginArea(new Rect(r.x + 14, r.y + 10, r.width - 28, r.height - 20));
			Header();
			GUILayout.Space(6);
			if (current == null) Desktop();
			else if (Time.realtimeSinceStartup < loadUntil) { GUILayout.FlexibleSpace(); GUILayout.Label("Loading " + current.title + "…", sTitle); GUILayout.FlexibleSpace(); }
			else
			{
				scroll = GUILayout.BeginScrollView(scroll);
				try { current.draw(); } catch (Exception e) { GUILayout.Label("This app crashed: " + e.Message, sBad); }
				GUILayout.EndScrollView();
			}
			Taskbar();
			GUILayout.EndArea();
			if (toast != null && Time.realtimeSinceStartup < toastUntil)
			{
				var tr = new Rect(r.x + r.width / 2f - 260f, r.yMax - 90f, 520f, 40f);
				GUI.DrawTexture(tr, texBar);
				GUI.Label(new Rect(tr.x + 10, tr.y + 4, tr.width - 20, tr.height - 8), toast, sSmall);
			}
		}

		private static void Header()
		{
			GUILayout.BeginHorizontal();
			GUILayout.Label(current == null ? "OS/Net" : current.title, sTitle);
			GUILayout.FlexibleSpace();
			if (current != null && GUILayout.Button("Desktop", sBtn, GUILayout.Width(90))) { current = null; scroll = Vector2.zero; }
			if (GUILayout.Button("Close (Esc)", sBtn, GUILayout.Width(100))) Do(Close);
			GUILayout.EndHorizontal();
		}

		private static void Desktop()
		{
			var d = Device.Current;
			GUILayout.Label(d != null ? "Running on: " + d.name : "", sMuted);
			if (State.D != null && State.D.infected) GUILayout.Label("Something is wrong with this system. Apps keep freezing. Open System to clean it.", sBad);
			int cols = 4, n = 0;
			GUILayout.BeginVertical();
			GUILayout.BeginHorizontal();
			foreach (var a in Apps)
			{
				string why;
				bool ok = Allowed(a, out why);
				if (!ok && why == "hidden") continue;
				string label = "<b>" + a.title + "</b>\n<size=11>" + (ok ? a.blurb : why) + "</size>";
				GUI.enabled = ok;
				if (GUILayout.Button(label, sIcon, GUILayout.Height(90), GUILayout.Width(250)))
				{
					current = a; scroll = Vector2.zero;
					float delay = d != null ? d.LoadSeconds : 0.5f;
					if (State.D != null && State.D.infected) delay += 2f;
					loadUntil = Time.realtimeSinceStartup + delay;
					OSNetPlugin.GainXp();
				}
				GUI.enabled = true;
				if (++n % cols == 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
			}
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();
			GUILayout.EndVertical();
			GUILayout.FlexibleSpace();
			int unread = State.D != null ? State.D.mail.Count(m => !m.read) : 0;
			if (unread > 0) GUILayout.Label(unread + " unread mail", sGood);
		}

		private static void Taskbar()
		{
			GUILayout.BeginHorizontal(sBox);
			GUILayout.Label(OSNetPlugin.Price(OSNetPlugin.OC, 0f) + "   " + OSNetPlugin.RM.ToString("0.00", CultureInfo.InvariantCulture) + " RM", sSmall);
			GUILayout.FlexibleSpace();
			GUILayout.Label("Computers " + OSNetPlugin.Skill.ToString("0.0", CultureInfo.InvariantCulture), sSmall);
			GUILayout.Space(20);
			string t = "";
			try { t = TimeOfDayAzure.instance.GetDayOfWeekString() + " " + TimeOfDayAzure.GetCurrentTime(State.Hour); } catch (Exception) { }
			GUILayout.Label("Day " + State.Day + "  " + t, sSmall);
			GUILayout.EndHorizontal();
		}

		// ---- small layout helpers shared by the apps ----
		internal static void H(string s) { GUILayout.Space(8); GUILayout.Label("<b>" + s + "</b>", sText); }
		internal static void P(string s) { GUILayout.Label(s, sText); }
		internal static void Muted(string s) { GUILayout.Label(s, sMuted); }
		internal static bool B(string s, float width = 0f) { return width > 0f ? GUILayout.Button(s, sBtn, GUILayout.Width(width)) : GUILayout.Button(s, sBtn); }
		internal static string Field(string s, float width) { return GUILayout.TextField(s ?? "", sField, GUILayout.Width(width)); }

		internal static int Amount(int value, int max)
		{
			GUILayout.BeginHorizontal(GUILayout.Width(170));
			bool shift = Event.current.shift;
			if (GUILayout.Button("-", sBtn, GUILayout.Width(26))) value -= shift ? 10 : 1;
			string s = GUILayout.TextField(value.ToString(), sField, GUILayout.Width(50));
			int v; if (int.TryParse(s, out v)) value = v;
			if (GUILayout.Button("+", sBtn, GUILayout.Width(26))) value += shift ? 10 : 1;
			if (GUILayout.Button("MAX", sBtn, GUILayout.Width(44))) value = max;
			GUILayout.EndHorizontal();
			return Mathf.Clamp(value, 1, Mathf.Max(1, max));
		}

		internal static string Search(string s)
		{
			GUILayout.BeginHorizontal();
			GUILayout.Label("Search", sSmall, GUILayout.Width(60));
			s = Field(s, 300);
			if (B("Clear", 60)) s = "";
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();
			return s;
		}
	}

	// While OS/Net is open, the game's key bindings and look/move axes report nothing.
	[HarmonyPatch]
	internal static class BlockBool
	{
		private static readonly string[] Names = { "IsKeyDown", "IsKeyUp", "IsKey", "GetKeyDown", "GetKeyDownKeyboardOnly", "GetKeyUp", "GetKey", "GetKeyWithHold", "GetAuxiliaryReloadDown" };
		private static IEnumerable<MethodBase> TargetMethods()
		{
			return AccessTools.GetDeclaredMethods(typeof(InputManager)).Where(m => Names.Contains(m.Name) && m.ReturnType == typeof(bool)).Cast<MethodBase>();
		}
		// Also blocked for one frame after closing (see BlockKeysUntilFrame), so the closing ESC does not open the game menu.
		private static bool Prefix(ref bool __result) { if (!Ui.Open && Time.frameCount > Ui.BlockKeysUntilFrame) return true; __result = false; return false; }
	}

	[HarmonyPatch]
	internal static class BlockAxis
	{
		private static IEnumerable<MethodBase> TargetMethods()
		{
			return AccessTools.GetDeclaredMethods(typeof(InputManager)).Where(m => m.Name.StartsWith("Get") && m.Name.EndsWith("Input") && m.ReturnType == typeof(float)).Cast<MethodBase>();
		}
		private static bool Prefix(ref float __result) { if (!Ui.Open) return true; __result = 0f; return false; }
	}
}
