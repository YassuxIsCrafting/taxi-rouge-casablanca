using System.Collections.Generic;
using UnityEngine;

namespace GTA.Economy
{
    /// <summary>What the player has bought: a taxi and homes. Persisted in PlayerPrefs, in the order of purchase.</summary>
    public static class Ownership
    {
        public const long TaxiPrice = 1500;
        const string Key = "gta.owned", Taxi = "taxi";
        static List<string> _owned;

        static List<string> Owned => _owned ??= new List<string>(PlayerPrefs.GetString(Key, "").Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries));

        public static bool HasTaxi => Owns(Taxi);
        public static bool Owns(string id) => Owned.Contains(id);
        /// <summary>The home bought last, where the game starts; null without one.</summary>
        public static string LastHome { get { for (int i = Owned.Count - 1; i >= 0; i--) if (Owned[i] != Taxi) return Owned[i]; return null; } }

        /// <summary>Pays and keeps it. False (and nothing changes) when already owned or too expensive.</summary>
        public static bool TryBuy(string id, long price)
        {
            if (Owns(id) || !PlayerMoney.Wallet.TrySpend(price)) return false;
            Owned.Add(id);
            Saved = string.Join(";", Owned);
            return true;
        }

        public static bool TryBuyTaxi() => TryBuy(Taxi, TaxiPrice);

        /// <summary>The saved list as text (tests put it back after themselves).</summary>
        public static string Saved
        {
            get => PlayerPrefs.GetString(Key, "");
            set { _owned = null; PlayerPrefs.SetString(Key, value); PlayerPrefs.Save(); }
        }
    }
}
