using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>Everything OS/Net remembers, one file per character, and the once-a-day updates.</summary>
	internal class SaveData
	{
		public int version = 1;
		public int lastDay = -1;
		public float cafePaidUntil;
		public int xpDay = -1;
		public float xpToday;
		public bool infected;
		public float trace;                                   // dark web heat, falls each day
		public Dictionary<string, float> price = new Dictionary<string, float>();
		public Dictionary<string, List<float>> history = new Dictionary<string, List<float>>();
		public Dictionary<string, int> shares = new Dictionary<string, int>();
		public Dictionary<string, float> paid = new Dictionary<string, float>();   // total OC paid per stock, for the average buy price
		public Dictionary<string, float> tomorrow = new Dictionary<string, float>(); // tomorrow's move set by today's news (-0.2..0.2)
		public Dictionary<string, float> soldToday = new Dictionary<string, float>(); // OC of goods the player sold today, by sector
		public List<Mail> mail = new List<Mail>();
		public List<Job> jobs = new List<Job>();
		public List<News> news = new List<News>();
		public int nextId = 1;
	}

	internal class Mail
	{
		public int id; public int day; public string from; public string subject; public string body;
		public string kind;          // "info", "scam", "order", "job", "bill"
		public bool read, acted;
		public int amountOC;        // what a scam asks for, or a bill
	}

	internal class Job
	{
		public int id; public int day; public string client; public int itemId; public int amount; public int reward; public int due;
		public bool accepted, done;
	}

	internal class News
	{
		public int day; public string title; public string body; public string stock; public bool insider;
	}

	internal static class State
	{
		internal static SaveData D;
		private static string loadedKey;
		private static float nextSave;

		internal static int Day { get { try { return TimeOfDayAzure.instance.dayCounter; } catch (Exception) { return 0; } } }
		internal static float Hour { get { try { return TimeOfDayAzure.instance.CurrentHours; } catch (Exception) { return 0f; } } }
		internal static float AbsHours { get { return Day * 24f + Hour; } }

		private static string Key()
		{
			try
			{
				var id = PlayerIdentity.identity;
				if (id == null) return null;
				return SaveController.SanitizeCharacterName(id.firstName, id.lastName);
			}
			catch (Exception) { return null; }
		}

		private static string PathFor(string key) { return Path.Combine(Path.Combine(Paths.ConfigPath, "OSNet"), key + ".json"); }

		internal static void EnsureLoaded()
		{
			string key = Key();
			if (key == null) { if (D == null) D = new SaveData(); return; }
			if (key == loadedKey && D != null) return;
			Save();
			loadedKey = key;
			D = null;
			try { string p = PathFor(key); if (File.Exists(p)) D = JsonConvert.DeserializeObject<SaveData>(File.ReadAllText(p)); }
			catch (Exception e) { OSNetPlugin.Warn("Load: " + e.Message); }
			if (D == null) D = new SaveData();
			Stocks.Init();
		}

		internal static void Save()
		{
			if (D == null || loadedKey == null) return;
			try
			{
				string p = PathFor(loadedKey);
				Directory.CreateDirectory(Path.GetDirectoryName(p));
				File.WriteAllText(p, JsonConvert.SerializeObject(D, Formatting.Indented));
			}
			catch (Exception e) { OSNetPlugin.Warn("Save: " + e.Message); }
		}

		// Runs every frame in game: the daily update, and a save now and then.
		internal static void Tick()
		{
			EnsureLoaded();
			if (D == null) return;
			int day = Day;
			if (D.lastDay < 0) { D.lastDay = day; NewDay(day, true); }
			else if (day > D.lastDay)
			{
				int steps = Mathf.Min(day - D.lastDay, 7);   // catch up after a long sleep, at most a week
				for (int i = steps - 1; i >= 0; i--) NewDay(day - i, false);
				D.lastDay = day;
				Save();
			}
			if (Time.realtimeSinceStartup > nextSave) { nextSave = Time.realtimeSinceStartup + 60f; Save(); }
		}

		private static void NewDay(int day, bool first)
		{
			try
			{
				if (!first) Stocks.DailyTick(day);
				NewsFeed.Daily(day);
				Jobs.Daily(day);
				MailBox.Daily(day, first);
				D.trace = Mathf.Max(0f, D.trace - 0.1f);
				D.soldToday.Clear();
			}
			catch (Exception e) { OSNetPlugin.Warn("New day: " + e.Message); }
		}

		internal static int NextId() { return D.nextId++; }
	}
}
