using UnityEngine;

namespace GTA.Economy
{
    /// <summary>The player's wallet for the session, persisted in PlayerPrefs ("money", dirhams). 200 DH on a fresh start.</summary>
    public static class PlayerMoney
    {
        const string Key = "gta.money";
        static Wallet _wallet;

        public static Wallet Wallet
        {
            get
            {
                if (_wallet != null) return _wallet;
                _wallet = new Wallet(PlayerPrefs.HasKey(Key) ? long.Parse(PlayerPrefs.GetString(Key)) : 200);
                _wallet.Changed += (_, v) => { PlayerPrefs.SetString(Key, v.ToString()); PlayerPrefs.Save(); };
                return _wallet;
            }
        }

        /// <summary>Tests: start again from a known amount without touching the saved value's format.</summary>
        public static void ResetTo(long amount) { _wallet = null; PlayerPrefs.SetString(Key, amount.ToString()); }
    }
}
