using UnityEngine;

namespace GTA.Economy
{
    /// <summary>The player's wallet for the session, persisted in PlayerPrefs ("money", dirhams). A new game starts with enough for a taxi.</summary>
    public static class PlayerMoney
    {
        public const long StartCapital = 2000;
        const string Key = "gta.money", CapitalKey = "gta.capital";
        static Wallet _wallet;

        public static Wallet Wallet
        {
            get
            {
                if (_wallet != null) return _wallet;
                long saved = PlayerPrefs.HasKey(Key) ? long.Parse(PlayerPrefs.GetString(Key)) : 0;
                if (!PlayerPrefs.HasKey(CapitalKey))        // given once, also to games saved before taxis were for sale
                {
                    saved += StartCapital;
                    PlayerPrefs.SetInt(CapitalKey, 1); PlayerPrefs.SetString(Key, saved.ToString()); PlayerPrefs.Save();
                }
                _wallet = new Wallet(saved);
                _wallet.Changed += (_, v) => { PlayerPrefs.SetString(Key, v.ToString()); PlayerPrefs.Save(); };
                return _wallet;
            }
        }

        /// <summary>Tests: start again from a known amount without touching the saved value's format.</summary>
        public static void ResetTo(long amount) { _wallet = null; PlayerPrefs.SetString(Key, amount.ToString()); PlayerPrefs.SetInt(CapitalKey, 1); }

        /// <summary>Tests: as if the game had never been played.</summary>
        public static void Forget() { _wallet = null; PlayerPrefs.DeleteKey(Key); PlayerPrefs.DeleteKey(CapitalKey); }
    }
}
