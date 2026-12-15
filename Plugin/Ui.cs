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
		// Styles shared with the apps (they draw with these), plus the ones only the window shell uses.
		internal static GUIStyle sTitle, sText, sSmall, sBtn, sGo, sBox, sGood, sBad, sMuted, sField, sHead;
		private static GUIStyle sBig, sHint, sTab, sTabOn, sBadge, sBadgeOn, sPageBg, sBar, sBarText, sValue, sToast;
		private static Texture2D texGround, texRail, texRowRule, texTrack, texAmber;

		// ---- palette: amber on near-black, like the game's own screens ----
		private static readonly Color cGround = new Color(0.059f, 0.051f, 0.039f, 1f);   // #0f0d0a  behind everything
		private static readonly Color cRail = new Color(0.071f, 0.063f, 0.047f, 1f);     // #12100c  tab column
		private static readonly Color cPage = new Color(0.102f, 0.090f, 0.071f, 1f);     // #1a1712  main area
		private static readonly Color cRule = new Color(0.227f, 0.204f, 0.149f, 1f);     // #3a3426  lines around the page
		private static readonly Color cRowRule = new Color(0.173f, 0.157f, 0.125f, 1f);  // #2c2820  lines between rows
		private static readonly Color cRailRule = new Color(0.149f, 0.133f, 0.102f, 1f); // #26221a  lines between tabs
		private static readonly Color cHover = new Color(0.133f, 0.114f, 0.075f, 1f);    // #221d13  tab under the mouse
		private static readonly Color cText = new Color(0.918f, 0.875f, 0.769f, 1f);     // #eadfc4
		private static readonly Color cMuted = new Color(0.659f, 0.612f, 0.502f, 1f);    // #a89c80
		private static readonly Color cAmber = new Color(0.890f, 0.627f, 0.184f, 1f);    // #e3a02f  the one accent
		private static readonly Color cAmberHi = new Color(0.949f, 0.757f, 0.306f, 1f);  // #f2c14e  pressed / focused
		private static readonly Color cDark = new Color(0.078f, 0.071f, 0.059f, 1f);     // #14120f  text on amber
		private static readonly Color cField = new Color(0.357f, 0.322f, 0.220f, 1f);    // #5b5238  field outline
		private static readonly Color cAlert = new Color(0.878f, 0.451f, 0.373f, 1f);    // #e0735f
		private static readonly Color cClear = new Color(0f, 0f, 0f, 0f);

		// The game's typewriter-looking font, if we can find one among the loaded fonts (headings and tabs only: it is wider than the default).
		private static Font typewriter; private static bool fontSearched;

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

		// ---- textures ----

		/// <summary>
		/// A 3x3 texture for GUIStyle 9-slicing: the chosen edges are drawn in <paramref name="line"/>, everything else in <paramref name="fill"/>.
		/// With a 1 px border on those sides, the style draws a crisp 1 px outline at any size (IMGUI has no "draw a border" call).
		/// </summary>
		private static Texture2D Slice(Color fill, Color line, bool left, bool top, bool right, bool bottom)
		{
			var t = new Texture2D(3, 3, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
			for (int x = 0; x < 3; x++)
				for (int y = 0; y < 3; y++) // y = 0 is the bottom row of the texture
				{
					bool edge = (left && x == 0) || (right && x == 2) || (bottom && y == 0) || (top && y == 2);
					t.SetPixel(x, y, edge ? line : fill);
				}
			t.Apply();
			return t;
		}

		private static Texture2D Solid(Color c) { var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; t.SetPixel(0, 0, c); t.Apply(); return t; }

		/// <summary>The border (in pixels) that matches a <see cref="Slice"/> texture: 1 px on the sides that have a line.</summary>
		private static RectOffset Edges(bool left, bool top, bool right, bool bottom) { return new RectOffset(left ? 1 : 0, right ? 1 : 0, top ? 1 : 0, bottom ? 1 : 0); }

		private static void FindFont()
		{
			if (fontSearched) return;
			fontSearched = true;
			try
			{
				var names = new List<string>();
				foreach (var f in Resources.FindObjectsOfTypeAll<Font>())
				{
					names.Add(f.name);
					string n = f.name.ToLowerInvariant();
					if (typewriter == null && (n.Contains("elite") || n.Contains("typewriter") || n.Contains("courier"))) typewriter = f;
				}
				// The list is logged once so a better font can be picked by name later.
				OSNetPlugin.Log("Fonts found: " + string.Join(", ", names.ToArray()) + (typewriter != null ? "  -> using " + typewriter.name : "  -> using the default font"));
			}
			catch (Exception e) { OSNetPlugin.Warn("Font search: " + e.Message); }
		}

		// ---- styles ----

		private static void Styles()
		{
			if (sTitle != null) return;
			FindFont();
			texGround = Solid(cGround);
			texRail = Solid(cRail);
			texRowRule = Solid(cRowRule);
			texTrack = Solid(cRailRule);
			texAmber = Solid(cAmber);

			// Text
			sTitle = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleLeft, normal = { textColor = cAmber } };
			sBig = new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleLeft, normal = { textColor = cText } };
			sHead = new GUIStyle(GUI.skin.label) { fontSize = 18, normal = { textColor = cAmber } };
			sText = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = true, normal = { textColor = cText } };
			sValue = new GUIStyle(sText) { fontStyle = FontStyle.Bold, wordWrap = false, alignment = TextAnchor.MiddleRight };
			sSmall = new GUIStyle(sText) { fontSize = 12 };
			sMuted = new GUIStyle(sSmall) { normal = { textColor = cMuted } };
			sHint = new GUIStyle(sText) { fontSize = 13, normal = { textColor = cMuted } };
			sGood = new GUIStyle(sSmall) { normal = { textColor = new Color(0.55f, 0.85f, 0.5f) } };
			sBad = new GUIStyle(sSmall) { normal = { textColor = cAlert } };
			if (typewriter != null) { sTitle.font = typewriter; sBig.font = typewriter; sHead.font = typewriter; }

			// Buttons: amber outline; filled amber when hovered; brighter when pressed.
			sBtn = new GUIStyle(GUI.skin.button)
			{
				fontSize = 13, richText = true, alignment = TextAnchor.MiddleCenter,
				border = Edges(true, true, true, true), padding = new RectOffset(12, 12, 5, 5), margin = new RectOffset(2, 2, 2, 2)
			};
			var outline = Slice(cClear, cAmber, true, true, true, true);
			var filled = Slice(cAmber, cAmber, true, true, true, true);
			var pressed = Slice(cAmberHi, cAmberHi, true, true, true, true);
			sBtn.normal.background = outline; sBtn.normal.textColor = cAmber;
			sBtn.focused.background = outline; sBtn.focused.textColor = cAmber;
			sBtn.hover.background = filled; sBtn.hover.textColor = cDark;
			sBtn.active.background = pressed; sBtn.active.textColor = cDark;

			// Main action: solid amber with bold dark text.
			sGo = new GUIStyle(sBtn) { fontStyle = FontStyle.Bold };
			sGo.normal.background = filled; sGo.normal.textColor = cDark;
			sGo.focused.background = filled; sGo.focused.textColor = cDark;
			sGo.hover.background = pressed; sGo.hover.textColor = cDark;
			sGo.active.background = pressed; sGo.active.textColor = cDark;

			// Text fields: dark box, muted outline, bright outline while typing.
			sField = new GUIStyle(GUI.skin.textField)
			{
				fontSize = 14, border = Edges(true, true, true, true), padding = new RectOffset(8, 8, 6, 6), margin = new RectOffset(2, 2, 2, 2)
			};
			var fieldBox = Slice(cGround, cField, true, true, true, true);
			var fieldFocus = Slice(cGround, cAmberHi, true, true, true, true);
			sField.normal.background = fieldBox; sField.hover.background = fieldBox; sField.active.background = fieldBox; sField.focused.background = fieldFocus;
			sField.normal.textColor = cText; sField.hover.textColor = cText; sField.active.textColor = cText; sField.focused.textColor = cText;

			// Rows: no fill, only a 1 px rule under them (the apps wrap each row in sBox).
			sBox = new GUIStyle(GUI.skin.box) { border = Edges(false, false, false, true), padding = new RectOffset(6, 6, 8, 8), margin = new RectOffset(0, 0, 0, 0) };
			sBox.normal.background = Slice(cClear, cRowRule, false, false, false, true);

			// Window shell
			sPageBg = new GUIStyle(GUI.skin.box) { border = Edges(true, true, false, false), padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
			sPageBg.normal.background = Slice(cPage, cRule, true, true, false, false);
			sToast = new GUIStyle(sPageBg) { border = Edges(true, true, true, true) };
			sToast.normal.background = Slice(cPage, cAmber, true, true, true, true);
			sBar = new GUIStyle(sPageBg) { border = Edges(false, true, false, false) };
			sBar.normal.background = Slice(cGround, cRailRule, false, true, false, false);
			sBarText = new GUIStyle(sText) { fontSize = 13, wordWrap = false, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.81f, 0.77f, 0.66f) } };

			// Tabs: dark with a rule under each; the open one is solid amber and sticks out into the page.
			sTab = new GUIStyle(GUI.skin.button)
			{
				fontSize = 16, alignment = TextAnchor.MiddleLeft, border = Edges(false, false, false, true),
				padding = new RectOffset(20, 40, 0, 0), margin = new RectOffset(0, 0, 0, 0)
			};
			var tab = Slice(cRail, cRailRule, false, false, false, true);
			var tabHover = Slice(cHover, cRailRule, false, false, false, true);
			sTab.normal.background = tab; sTab.focused.background = tab; sTab.hover.background = tabHover; sTab.active.background = tabHover;
			sTab.normal.textColor = cText; sTab.focused.textColor = cText; sTab.hover.textColor = cText; sTab.active.textColor = cText;
			sTabOn = new GUIStyle(sTab) { fontStyle = FontStyle.Bold };
			var tabOn = Slice(cAmber, cAmber, false, false, false, true);
			sTabOn.normal.background = tabOn; sTabOn.focused.background = tabOn; sTabOn.hover.background = tabOn; sTabOn.active.background = tabOn;
			sTabOn.normal.textColor = cDark; sTabOn.focused.textColor = cDark; sTabOn.hover.textColor = cDark; sTabOn.active.textColor = cDark;
			if (typewriter != null) { sTab.font = typewriter; sTabOn.font = typewriter; }

			// Little count on a tab (unread mail): a 1 px outline around the number.
			sBadge = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, border = Edges(true, true, true, true), normal = { textColor = cText } };
			sBadge.normal.background = Slice(cClear, cText, true, true, true, true);
			sBadgeOn = new GUIStyle(sBadge) { normal = { textColor = cDark } };
			sBadgeOn.normal.background = Slice(cClear, cDark, true, true, true, true);
		}

		// ---- opening apps ----

		private static void OpenApp(App a)
		{
			current = a; scroll = Vector2.zero;
			var d = Device.Current;
			float delay = d != null ? d.LoadSeconds : 0.5f;
			if (State.D != null && State.D.infected) delay += 2f;
			loadUntil = Time.realtimeSinceStartup + delay;
			OSNetPlugin.GainXp();
		}

		private static void GoHome() { current = null; scroll = Vector2.zero; }

		// ---- the window ----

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

			// Layout numbers (pixels)
			const float headH = 46f, barH = 38f, railW = 212f, stick = 20f, tabH = 42f;
			float w = Mathf.Min(1280f, Screen.width - 60f), h = Mathf.Min(740f, Screen.height - 60f);
			var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
			var page = new Rect(r.x + railW, r.y + headH, r.width - railW, r.height - headH - barH);
			var d = Device.Current;

			GUI.DrawTexture(r, texGround);

			// Header: name, device, close button
			GUILayout.BeginArea(new Rect(r.x + 20, r.y, r.width - 40, headH));
			GUILayout.BeginHorizontal();
			GUILayout.Label("OS/Net", sTitle, GUILayout.Height(headH));
			if (d != null) { GUILayout.Space(16); GUILayout.Label(d.name, sHint, GUILayout.Height(headH)); }
			GUILayout.FlexibleSpace();
			GUILayout.BeginVertical();
			GUILayout.Space(8);
			if (GUILayout.Button("Close (Esc)", sBtn, GUILayout.Width(110), GUILayout.Height(30))) Do(Close);
			GUILayout.EndVertical();
			GUILayout.EndHorizontal();
			GUILayout.EndArea();

			// Tab column background, then the page. Tabs are drawn after the page so the open one can overlap its edge.
			GUI.DrawTexture(new Rect(r.x, page.y, railW, page.height), texRail);
			GUI.Box(page, GUIContent.none, sPageBg);

			int unread = State.D != null ? State.D.mail.Count(m => !m.read) : 0;
			App clicked = null; bool home = false;
			float ty = page.y + 6f;
			if (GUI.Button(new Rect(r.x, ty, current == null ? railW + stick : railW, tabH), "Home", current == null ? sTabOn : sTab)) home = true;
			ty += tabH;
			foreach (var a in Apps)
			{
				string why;
				bool ok = Allowed(a, out why);
				if (!ok && why == "hidden") continue;
				bool on = current == a;
				GUI.enabled = ok;   // locked apps stay visible but greyed; the reason is listed on the Home page
				if (GUI.Button(new Rect(r.x, ty, on ? railW + stick : railW, tabH), a.title, on ? sTabOn : sTab) && ok && !on) clicked = a;
				GUI.enabled = true;
				if (a.id == "mail" && unread > 0)
					GUI.Label(new Rect(r.x + railW - 52f, ty + 10f, 30f, 22f), unread > 99 ? "99+" : unread.ToString(), on ? sBadgeOn : sBadge);
				ty += tabH;
			}
			if (home) GoHome();
			else if (clicked != null) OpenApp(clicked);

			// Page content: a big title, what the app is for, then the app itself
			GUILayout.BeginArea(new Rect(page.x + 44f, page.y + 18f, page.width - 44f - 24f, page.height - 30f));
			GUILayout.Label(current == null ? "Home" : current.title, sBig);
			string sub = current == null ? "Your accounts, and the quickest ways to get things done." : current.blurb;
			if (!string.IsNullOrEmpty(sub)) GUILayout.Label(sub, sHint);
			GUILayout.Space(10);
			if (current != null && Time.realtimeSinceStartup < loadUntil)
			{
				GUILayout.Label("Loading " + current.title + "…", sHead);
			}
			else
			{
				scroll = GUILayout.BeginScrollView(scroll);
				try { if (current == null) HomePage(); else current.draw(); }
				catch (Exception e) { GUILayout.Label("This app crashed: " + e.Message, sBad); }
				GUILayout.EndScrollView();
			}
			GUILayout.EndArea();

			Taskbar(new Rect(r.x, r.yMax - barH, r.width, barH));

			if (toast != null && Time.realtimeSinceStartup < toastUntil)
			{
				var tr = new Rect(r.x + r.width / 2f - 260f, r.yMax - barH - 56f, 520f, 40f);
				GUI.Box(tr, GUIContent.none, sToast);
				GUI.Label(new Rect(tr.x + 12, tr.y + 4, tr.width - 24, tr.height - 8), toast, sSmall);
			}
		}

		// One line of the "Your accounts" list: label on the left, value on the right, a thin rule under it.
		private static void LedgerLine(string label, string value)
		{
			GUILayout.BeginHorizontal();
			GUILayout.Label(label, sText);
			GUILayout.FlexibleSpace();
			GUILayout.Label(value, sValue);
			GUILayout.EndHorizontal();
			Rule();
		}

		private static void Rule()
		{
			Rect rr = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
			if (Event.current.type == EventType.Repaint) GUI.DrawTexture(rr, texRowRule);
		}

		private static void HomePage()
		{
			var d = Device.Current;
			if (State.D != null && State.D.infected) GUILayout.Label("Something is wrong with this system. Apps keep freezing. Open System to clean it.", sBad);

			// Accounts
			H("Your accounts");
			GUILayout.BeginVertical(GUILayout.Width(540));
			LedgerLine("Cash", OSNetPlugin.Price(OSNetPlugin.OC, 0f));
			LedgerLine("Cash", OSNetPlugin.RM.ToString("0.00", CultureInfo.InvariantCulture) + " RM");
			LedgerLine("Computers level", OSNetPlugin.Skill.ToString("0.0", CultureInfo.InvariantCulture));
			int unread = State.D != null ? State.D.mail.Count(m => !m.read) : 0;
			LedgerLine("Unread mail", unread.ToString());
			if (d != null) LedgerLine("Running on", d.name);
			GUILayout.EndVertical();

			// Quick actions: the three things people open this for most
			H("Quick actions");
			GUILayout.BeginHorizontal();
			QuickAction("trader", "Sell what you carry");
			QuickAction("market", "Order from a shop");
			QuickAction("tenement", "Check your rent");
			QuickAction("bank", "Open the bank");
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();

			// Every app with what it does, and why a locked one is locked
			H("Apps");
			foreach (var a in Apps)
			{
				string why;
				bool ok = Allowed(a, out why);
				if (!ok && why == "hidden") continue;
				GUILayout.BeginHorizontal(sBox);
				GUILayout.BeginVertical();
				GUILayout.Label("<b>" + a.title + "</b>", sText);
				GUILayout.Label(ok ? a.blurb : why, ok ? sMuted : sBad);
				GUILayout.EndVertical();
				GUILayout.FlexibleSpace();
				GUI.enabled = ok;
				if (GUILayout.Button("Open", sBtn, GUILayout.Width(90))) OpenApp(a);
				GUI.enabled = true;
				GUILayout.EndHorizontal();
			}
		}

		private static void QuickAction(string id, string label)
		{
			App a = Apps.Find(x => x.id == id);
			string why;
			if (a == null || !Allowed(a, out why)) return;   // not available on this device: no button
			if (GUILayout.Button(label, sBtn, GUILayout.Height(34))) OpenApp(a);
		}

		private static void Taskbar(Rect bar)
		{
			GUI.Box(bar, GUIContent.none, sBar);
			GUILayout.BeginArea(new Rect(bar.x + 20, bar.y + 1, bar.width - 40, bar.height - 1));
			GUILayout.BeginHorizontal();
			GUILayout.Label(OSNetPlugin.Price(OSNetPlugin.OC, 0f) + "     " + OSNetPlugin.RM.ToString("0.00", CultureInfo.InvariantCulture) + " RM", sBarText, GUILayout.Height(bar.height - 1));
			GUILayout.FlexibleSpace();
			GUILayout.Label("Computers " + OSNetPlugin.Skill.ToString("0.0", CultureInfo.InvariantCulture), sBarText, GUILayout.Height(bar.height - 1));
			GUILayout.Space(8);
			// Small meter: how far through the current Computers level you are (the part after the decimal point)
			Rect mr = GUILayoutUtility.GetRect(90f, bar.height - 1, GUILayout.Width(90f));
			float frac = Mathf.Clamp01((float)OSNetPlugin.Skill - Mathf.Floor((float)OSNetPlugin.Skill));
			GUI.DrawTexture(new Rect(mr.x, mr.center.y - 3f, 90f, 6f), texTrack);
			GUI.DrawTexture(new Rect(mr.x, mr.center.y - 3f, 90f * frac, 6f), texAmber);
			GUILayout.FlexibleSpace();
			string t = "";
			try { t = TimeOfDayAzure.instance.GetDayOfWeekString() + " " + TimeOfDayAzure.GetCurrentTime(State.Hour); } catch (Exception) { }
			GUILayout.Label("Day " + State.Day + "   " + t, sBarText, GUILayout.Height(bar.height - 1));
			GUILayout.EndHorizontal();
			GUILayout.EndArea();
		}

		// ---- small layout helpers shared by the apps ----
		internal static void H(string s) { GUILayout.Space(12); GUILayout.Label(s, sHead); }
		internal static void P(string s) { GUILayout.Label(s, sText); }
		internal static void Muted(string s) { GUILayout.Label(s, sMuted); }
		internal static bool B(string s, float width = 0f) { return width > 0f ? GUILayout.Button(s, sBtn, GUILayout.Width(width)) : GUILayout.Button(s, sBtn); }
		/// <summary>Main action button (solid amber), for the one thing a screen is mostly about.</summary>
		internal static bool Go(string s, float width = 0f) { return width > 0f ? GUILayout.Button(s, sGo, GUILayout.Width(width)) : GUILayout.Button(s, sGo); }
		internal static string Field(string s, float width) { return GUILayout.TextField(s ?? "", sField, GUILayout.Width(width)); }

		internal static int Amount(int value, int max)
		{
			GUILayout.BeginHorizontal(GUILayout.Width(190));
			bool shift = Event.current.shift;
			if (GUILayout.Button("-", sBtn, GUILayout.Width(28))) value -= shift ? 10 : 1;
			string s = GUILayout.TextField(value.ToString(), sField, GUILayout.Width(54));
			int v; if (int.TryParse(s, out v)) value = v;
			if (GUILayout.Button("+", sBtn, GUILayout.Width(28))) value += shift ? 10 : 1;
			if (GUILayout.Button("MAX", sBtn, GUILayout.Width(48))) value = max;
			GUILayout.EndHorizontal();
			return Mathf.Clamp(value, 1, Mathf.Max(1, max));
		}

		internal static string Search(string s)
		{
			GUILayout.BeginHorizontal();
			GUILayout.Label("Search", sSmall, GUILayout.Width(60));
			s = Field(s, 340);
			if (B("Clear", 70)) s = "";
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
