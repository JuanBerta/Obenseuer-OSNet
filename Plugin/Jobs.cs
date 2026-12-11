using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>Job board: people post deliveries (N of an item by a day). Send them by courier for the reward.</summary>
	internal static class Jobs
	{
		private static readonly string[] Clients = { "Fredrik", "Henning", "Sirkku", "Teuvo", "Kalle Ketku", "Ivan Kapustanov", "Astrid Vinsjö", "Irma Kött", "Reijo Rautakaivos", "Anna Markkanen", "Ms. Lotina", "Keke Roinaneva", "a tenant in Deekula B", "the Mallment caretaker" };

		internal static void Daily(int day)
		{
			var d = State.D;
			foreach (var j in d.jobs.Where(j => j.accepted && !j.done && day > j.due).ToList())
				MailBox.Add(j.client, "Job expired", "You didn't deliver the " + Name(j.itemId) + " in time. Maybe next time.", "job");
			d.jobs.RemoveAll(j => j.done || day > j.due || (!j.accepted && j.day < day));
			var rng = new System.Random(day * 6007 + 3);
			var pool = new List<Item>();
			foreach (var v in Data.Vendors.Where(v => v.SellsItems))
				foreach (var kv in v.Stock())
				{
					var it = kv.Key;
					if (it.BaseValue >= 5 && it.BaseValue <= 400 && !pool.Contains(it)) pool.Add(it);
				}
			if (pool.Count == 0) return;
			int offers = 3 - d.jobs.Count(j => !j.accepted);
			for (int k = 0; k < offers; k++)
			{
				var it = pool[rng.Next(pool.Count)];
				int amount = Mathf.Clamp(Mathf.RoundToInt(600f / Mathf.Max(5, it.BaseValue) * (float)(0.5 + rng.NextDouble())), 1, 20);
				int reward = Mathf.RoundToInt(it.BaseValue * amount * (1.4f + (float)rng.NextDouble() * 0.6f)) + 20;
				d.jobs.Add(new Job { id = State.NextId(), day = day, client = Clients[rng.Next(Clients.Length)], itemId = it.ID, amount = amount, reward = reward, due = day + 2 });
			}
		}

		private static string Name(int id) { var it = Data.Item(id); return it != null ? it.Title : "item #" + id; }

		internal static void Draw()
		{
			var d = State.D;
			Ui.Muted("Accept a job, get the items, then send them by courier before the deadline. Up to 3 jobs at a time. New offers every day.");
			if (d.jobs.Count == 0) { Ui.Muted("No offers today. Check again tomorrow."); return; }
			int active = d.jobs.Count(j => j.accepted && !j.done);
			foreach (var j in d.jobs.ToList())
			{
				float have = 0f; try { have = Inventory.instance.CountItems(new ItemReference(Data.Item(j.itemId))); } catch (Exception) { }
				GUILayout.BeginHorizontal(Ui.sBox);
				GUILayout.Label("<b>" + j.client + "</b> wants " + j.amount + " × " + Name(j.itemId) + "\n<size=11>Pays " + j.reward + " OC · by the end of day " + j.due + " · you carry " + Mathf.FloorToInt(have) + "</size>", Ui.sText, GUILayout.Width(620));
				GUILayout.FlexibleSpace();
				if (!j.accepted)
				{
					GUI.enabled = active < 3;
					if (Ui.B("Accept", 90)) { j.accepted = true; OSNetPlugin.GainXp(); MailBox.Add(j.client, "Deal: " + j.amount + " × " + Name(j.itemId), "Great, send them over by day " + j.due + ". I'll pay " + j.reward + " OC on delivery.", "job"); }
					GUI.enabled = true;
				}
				else
				{
					GUI.enabled = have >= j.amount;
					if (Ui.B("Send by courier", 140)) { var jj = j; Ui.Do(() => Deliver(jj)); }
					GUI.enabled = true;
					if (Ui.B("Give up", 80)) d.jobs.Remove(j);
				}
				GUILayout.EndHorizontal();
			}
		}

		private static void Deliver(Job j)
		{
			if (!Inventory.instance.CheckForItem(j.itemId, j.amount)) { Ui.Toast("You don't have " + j.amount + " × " + Name(j.itemId) + "."); return; }
			Inventory.instance.RemoveItems(j.itemId, j.amount);
			Money.instance.AddMoney(j.reward, Money.Currency.OC);
			j.done = true;
			OSNetPlugin.GainXp(3f);
			MailBox.Add(j.client, "Thanks!", "Got the " + Name(j.itemId) + ". Here's your " + j.reward + " OC.", "job");
			Ui.Toast("Delivered. +" + j.reward + " OC.");
		}
	}
}
