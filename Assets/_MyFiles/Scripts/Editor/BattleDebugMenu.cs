using Brawler.Combat;
using Brawler.Level;
using Brawler.Player;
using UnityEditor;
using UnityEngine;

namespace Brawler.Editor
{
    /// <summary>
    /// Play-mode menu twins of the Proving Grounds battle keys (F6, F9, F8), plus a jump to the shades, so a battle can
    /// be started from the menu bar or by tools that can't send function keys to the Game view.
    /// </summary>
    internal static class BattleDebugMenu
    {
        private const string Menu = "Brawler/Proving Grounds/";

        [MenuItem(Menu + "Go To Shades", false, 100)]
        private static void GoToShades()
        {
            var player = Object.FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                player.Teleport(new Vector3(42f, 0.05f, 0f));
            }
        }

        [MenuItem(Menu + "Battle Nearest (F6)", false, 101)]
        private static void BattleNearest()
        {
            Keys()?.StartBattle(BattleOpener.Neutral);
        }

        [MenuItem(Menu + "Battle Ambushed (F9)", false, 102)]
        private static void BattleAmbushed()
        {
            Keys()?.StartBattle(BattleOpener.Ambushed);
        }

        [MenuItem(Menu + "Win Battle (F8)", false, 103)]
        private static void WinBattle()
        {
            Keys()?.WinBattle();
        }

        [MenuItem(Menu + "Go To Shades", true)]
        [MenuItem(Menu + "Battle Nearest (F6)", true)]
        [MenuItem(Menu + "Battle Ambushed (F9)", true)]
        [MenuItem(Menu + "Win Battle (F8)", true)]
        private static bool IsPlaying()
        {
            return EditorApplication.isPlaying;
        }

        private static ProvingGroundsKeys Keys()
        {
            return Object.FindAnyObjectByType<ProvingGroundsKeys>();
        }
    }
}
