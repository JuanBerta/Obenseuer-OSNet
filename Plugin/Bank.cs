using System;
using System.Globalization;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>Bank: balance, OC/RM exchange and loans (paid back through one of the game's own invoices).</summary>
	internal static class Bank
	{
		private static string ocIn = "100", rmIn = "10", loanIn = "500";

		internal static void Draw()
		{
			Ui.H("Balance");
			Ui.P(OSNetPlugin.Price(OSNetPlugin.OC, 0f) + "   ·   " + OSNetPlugin.RM.ToString("0.00", CultureInfo.InvariantCulture) + " RM");
			float rate = 0.1f; try { rate = Money.instance.OCtoRM; } catch (Exception) { }
			float fee = OSNetPlugin.ExchangeFee.Value;

			Ui.H("Exchange");
			Ui.Muted("1 RM = " + Mathf.RoundToInt(1f / rate) + " OC. Fee " + Mathf.RoundToInt(fee * 100f) + "%.");
			GUILayout.BeginHorizontal();
			GUILayout.Label("OC to RM", Ui.sSmall, GUILayout.Width(80)); ocIn = Ui.Field(ocIn, 90);
			int oc; int.TryParse(ocIn, out oc);
			float getRm = Mathf.Floor(oc * rate * (1f - fee) * 100f) / 100f;
			if (Ui.B("Exchange for " + getRm.ToString("0.00", CultureInfo.InvariantCulture) + " RM", 220) && oc > 0) Ui.Do(() =>
			{
				if (!OSNetPlugin.Pay(oc, 0f, "the exchange")) return;
				Money.instance.AddMoney(getRm, Money.Currency.RM); OSNetPlugin.GainXp(); Ui.Toast("Exchanged " + oc + " OC for " + getRm.ToString("0.00", CultureInfo.InvariantCulture) + " RM.");
			});
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();
			GUILayout.BeginHorizontal();
			GUILayout.Label("RM to OC", Ui.sSmall, GUILayout.Width(80)); rmIn = Ui.Field(rmIn, 90);
			float rm; float.TryParse(rmIn, NumberStyles.Float, CultureInfo.InvariantCulture, out rm);
			int getOc = Mathf.FloorToInt(rm / rate * (1f - fee));
			if (Ui.B("Exchange for " + getOc + " OC", 220) && rm > 0f) Ui.Do(() =>
			{
				if (!OSNetPlugin.Pay(0, rm, "the exchange")) return;
				Money.instance.AddMoney(getOc, Money.Currency.OC); OSNetPlugin.GainXp(); Ui.Toast("Exchanged " + rm.ToString("0.00", CultureInfo.InvariantCulture) + " RM for " + getOc + " OC.");
			});
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();

			Ui.H("Loan");
			// MaxLoan is the limit of the game's own bank (read from the game, see ReadGameLimit). -1 = could not be read.
			int max = MaxLoan;
			float interest = OSNetPlugin.LoanInterest.Value;
			if (max < 0)
			{
				Ui.Muted("The bank's loan limit can't be read right now. Try again in a moment, or after visiting your tenement.");
			}
			else
			{
				Ui.Muted("Borrow up to " + max + " OC: the same limit as the bank's own loans. You get an invoice for the loan + " + Mathf.RoundToInt(interest * 100f) + "%, due in " + OSNetPlugin.LoanDays.Value + " days. The game's invoice rules apply if you don't pay it.");
				GUILayout.BeginHorizontal();
				GUILayout.Label("Amount (OC)", Ui.sSmall, GUILayout.Width(90)); loanIn = Ui.Field(loanIn, 90);
				// Keep the typed amount between 0 and the limit.
				int loan; int.TryParse(loanIn, out loan); loan = Mathf.Clamp(loan, 0, max);
				// What the player has to pay back: the loan plus the interest, rounded up.
				int back = Mathf.CeilToInt(loan * (1f + interest));
				if (Ui.B("Borrow " + loan + " OC (pay back " + back + ")", 280) && loan > 0) Ui.Do(() =>
				{
					// The money arrives now; the debt is a normal game invoice that is due later.
					Money.instance.AddMoney(loan, Money.Currency.OC);
					try { InvoiceController.instance.CreateInvoice("Stalburg Loan Office", new Money.money(back, 0f), OSNetPlugin.LoanDays.Value); }
					catch (Exception e) { OSNetPlugin.Warn("Loan invoice: " + e.Message); }
					OSNetPlugin.GainXp(2f);
					MailBox.Add("Stalburg Loan Office", "Your loan of " + loan + " OC", "The money is in your account. Your invoice of " + back + " OC is on its way: pay it within " + OSNetPlugin.LoanDays.Value + " days.", "bill");
					Ui.Toast("Borrowed " + loan + " OC. An invoice for " + back + " OC is coming.");
					nextRead = 0f; // read the limit again next frame
				});
				GUILayout.FlexibleSpace();
				GUILayout.EndHorizontal();
			}

			Ui.H("Item bank");
			if (Links.HasBankInventory) { if (Ui.B("Open the item bank (Bank Inventory)", 300)) Ui.Do(Links.OpenItemBank); }
			else Ui.Muted("Install the Bank Inventory mod to reach your item bank from here.");
		}

		// ---- Loan limit: taken from the game, not from the Computers skill ----
		// The mod has its own class called Bank, so the game's Bank class is written as "global::Bank".
		private static global::Bank gameBank;
		private static int cachedMax = -1;   // last value read (-1 = not available)
		private static float nextRead;       // the game's calculation is only repeated once a second

		/// <summary>Most OC the player can borrow, the same number the bank's own loan slider offers. -1 if it can't be read.</summary>
		internal static int MaxLoan
		{
			get
			{
				if (Time.unscaledTime < nextRead) return cachedMax;
				nextRead = Time.unscaledTime + 1f;
				cachedMax = ReadGameLimit();
				return cachedMax;
			}
		}

		private static int ReadGameLimit()
		{
			try
			{
				// The game's Bank has no static "instance", so look for it in the loaded scenes.
				// Unity objects can be "fake null" after a scene change, so == null also catches destroyed ones.
				if (gameBank == null)
				{
					foreach (var b in Resources.FindObjectsOfTypeAll<global::Bank>())
						if (b.gameObject.scene.IsValid()) { gameBank = b; break; } // IsValid() skips prefabs and assets
				}
				if (gameBank == null) return -1;
				// The game's own calculation: the smallest of the money supply, a fixed cap and the tenement income, minus the debt already owed.
				// (If the player has no bank account yet, the game creates an empty one here, as it does when you ask the banker.)
				Money.money m = gameBank.CalculateMaximumLoan();
				// The game adds the other currency into its LoanCurrency (RM or OC). We want the result in OC (1 RM = 10 OC in that formula).
				float oc = gameBank.LoanCurrency == Money.Currency.RM ? m.RM * 10f : (float)m.OC;
				return Mathf.Max(0, Mathf.FloorToInt(oc));
			}
			catch (Exception e) { OSNetPlugin.Warn("Loan limit: " + e.Message); return -1; }
		}
	}
}
