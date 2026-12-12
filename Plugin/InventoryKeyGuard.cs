using System;
using HarmonyLib;
using UnityEngine;

namespace OSNetMod
{
	/// <summary>
	/// The OS/Net key is I by default, which is also the game's inventory key. While that key is held (and no game menu
	/// is open) the game's "Inventory" key-down is hidden, so holding it boots OS/Net without opening the inventory.
	/// A short tap opens the inventory when the key is released instead. Controllers and closing an open menu are untouched.
	/// </summary>
	[HarmonyPatch(typeof(InputManager), nameof(InputManager.GetKeyDown), new[] { typeof(string) })]
	internal static class InventoryKeyGuard
	{
		private static bool Prefix(string key, ref bool __result)
		{
			if (key != "Inventory" || Ui.Open) return true;
			try
			{
				if (!SharesInventoryKey() || MenuVisible() || !Input.GetKey(OpenKey())) return true;
			}
			catch (Exception) { return true; }
			__result = false;
			return false;
		}

		private static KeyCode OpenKey() { return OSNetPlugin.OpenKey.Value.MainKey; }

		internal static bool SharesInventoryKey()
		{
			try { return InputManager.instance != null && InputManager.instance.GetKeyCode("Inventory", true) == OpenKey(); }
			catch (Exception) { return false; }
		}

		internal static bool MenuVisible()
		{
			try { return GameUIController.instance != null && GameUIController.instance.IsMenuVisible; }
			catch (Exception) { return false; }
		}

		internal static void OpenInventory()
		{
			try
			{
				var gc = GameController.instance;
				if (MenuVisible() || SaveController.Loading || gc == null || gc.inventoryDisabled || gc.keysDisabled) return;
				GameUIController.instance.ToggleGameMenu(false, true, MenuPanels.None, MenuPageNames.Inventory);
			}
			catch (Exception e) { OSNetPlugin.Warn("Open inventory: " + e.Message); }
		}
	}
}
