using System.Collections.Generic;
using GTA.Economy;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace GTA.Tests
{
    /// <summary>
    /// The Editor hears the keyboard even when another window has the focus: an E typed elsewhere took the player out of the
    /// car in the middle of a test. Real devices are off while the play mode tests run.
    /// The saved game is put aside too: with a home bought, every test would start in front of it.
    /// </summary>
    [SetUpFixture]
    public class NoRealInput
    {
        readonly List<InputDevice> _off = new();
        string _owned; long _money;

        [OneTimeSetUp]
        public void Off()
        {
            _owned = Ownership.Saved; _money = PlayerMoney.Wallet.Balance; Ownership.Saved = "";
            foreach (var d in InputSystem.devices) if (d.enabled) _off.Add(d);
            foreach (var d in _off) InputSystem.DisableDevice(d);
            UnityEngine.Debug.Log($"[NoRealInput] {_off.Count} devices off");
        }

        [OneTimeTearDown]
        public void On() { Ownership.Saved = _owned; PlayerMoney.ResetTo(_money); foreach (var d in _off) if (d.added) InputSystem.EnableDevice(d); }
    }
}
