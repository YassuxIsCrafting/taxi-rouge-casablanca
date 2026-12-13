using System;
using UnityEngine;

namespace GTA.Economy
{
    /// <summary>Player money in Moroccan dirhams (MAD). Pure C# so it is unit-testable and saveable.</summary>
    [Serializable]
    public sealed class Wallet
    {
        [SerializeField] long balance;
        public long Balance => balance;
        public event Action<long, long> Changed; // (oldBalance, newBalance)

        public Wallet(long initial = 0) => balance = Math.Max(0, initial);

        public void Add(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Set(balance + amount);
        }

        public bool TrySpend(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (amount > balance) return false;
            Set(balance - amount);
            return true;
        }

        void Set(long value)
        {
            var old = balance;
            balance = value;
            if (old != value) Changed?.Invoke(old, value);
        }

        public string ToJson() => JsonUtility.ToJson(this);
        public void FromJson(string json) { var old = balance; JsonUtility.FromJsonOverwrite(json, this); if (old != balance) Changed?.Invoke(old, balance); }
    }
}
