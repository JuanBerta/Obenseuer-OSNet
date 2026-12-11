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
			int max = MaxLoan;
			float interest = OSNetPlugin.LoanInterest.Value;
			Ui.Muted("Borrow up to " + max + " OC (more with a higher Computers level). You get an invoice for the loan + " + Mathf.RoundToInt(interest * 100f) + "%, due in " + OSNetPlugin.LoanDays.Value + " days. The game's invoice rules apply if you don't pay it.");
			GUILayout.BeginHorizontal();
			GUILayout.Label("Amount (OC)", Ui.sSmall, GUILayout.Width(90)); loanIn = Ui.Field(loanIn, 90);
			int loan; int.TryParse(loanIn, out loan); loan = Mathf.Clamp(loan, 0, max);
			int back = Mathf.CeilToInt(loan * (1f + interest));
			if (Ui.B("Borrow " + loan + " OC (pay back " + back + ")", 280) && loan > 0) Ui.Do(() =>
			{
				Money.instance.AddMoney(loan, Money.Currency.OC);
				try { InvoiceController.instance.CreateInvoice("Stalburg Loan Office", new Money.money(back, 0f), OSNetPlugin.LoanDays.Value); }
				catch (Exception e) { OSNetPlugin.Warn("Loan invoice: " + e.Message); }
				OSNetPlugin.GainXp(2f);
				MailBox.Add("Stalburg Loan Office", "Your loan of " + loan + " OC", "The money is in your account. Your invoice of " + back + " OC is on its way: pay it within " + OSNetPlugin.LoanDays.Value + " days.", "bill");
				Ui.Toast("Borrowed " + loan + " OC. An invoice for " + back + " OC is coming.");
			});
			GUILayout.FlexibleSpace();
			GUILayout.EndHorizontal();

			Ui.H("Item bank");
			if (Links.HasBankInventory) { if (Ui.B("Open the item bank (Bank Inventory)", 300)) Ui.Do(Links.OpenItemBank); }
			else Ui.Muted("Install the Bank Inventory mod to reach your item bank from here.");
		}

		internal static int MaxLoan { get { return Mathf.RoundToInt(OSNetPlugin.MaxLoan.Value * Mathf.Clamp(0.2f + OSNetPlugin.Level * 0.08f, 0.2f, 1f)); } }
	}
}
