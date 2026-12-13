using System;
using System.Collections.Generic;
using System.IO;
using GTA.Core;
using UnityEngine;

namespace GTA.SaveSystem
{
    /// <summary>Anything that persists state (player, wallet, missions, world clock...) implements this and registers.</summary>
    public interface ISaveable
    {
        /// <summary>Stable unique key, e.g. "economy.wallet".</summary>
        string SaveKey { get; }
        string CaptureState();
        void RestoreState(string json);
    }

    [Serializable]
    public class SaveEntry { public string key; public string json; }

    [Serializable]
    public class SaveGame
    {
        public const int CurrentVersion = 1;
        public int version = CurrentVersion;
        public string savedAtUtc;
        public string gameVersion;
        public List<SaveEntry> entries = new();
    }

    public interface ISaveService
    {
        void Register(ISaveable saveable);
        void Unregister(ISaveable saveable);
        void Save(int slot);
        bool Load(int slot);
        bool Exists(int slot);
        void Delete(int slot);
    }

    /// <summary>
    /// JSON slot saves in Application.persistentDataPath/Saves. Writes go to a temp file first and are then
    /// swapped in, so a crash during save never corrupts the previous slot. Platform layers (console save APIs)
    /// can later replace <see cref="ISaveStorage"/> without touching gameplay code.
    /// </summary>
    public sealed class SaveManager : ISaveService
    {
        readonly Dictionary<string, ISaveable> _saveables = new();
        readonly ISaveStorage _storage;

        public SaveManager(ISaveStorage storage) => _storage = storage;

        public void Register(ISaveable saveable) => _saveables[saveable.SaveKey] = saveable;
        public void Unregister(ISaveable saveable)
        {
            if (_saveables.TryGetValue(saveable.SaveKey, out var s) && s == saveable) _saveables.Remove(saveable.SaveKey);
        }

        public void Save(int slot)
        {
            var game = new SaveGame { savedAtUtc = DateTime.UtcNow.ToString("o"), gameVersion = Application.version };
            foreach (var kv in _saveables) game.entries.Add(new SaveEntry { key = kv.Key, json = kv.Value.CaptureState() });
            _storage.Write(SlotName(slot), JsonUtility.ToJson(game, true));
        }

        public bool Load(int slot)
        {
            if (!_storage.TryRead(SlotName(slot), out var text)) return false;
            var game = JsonUtility.FromJson<SaveGame>(text);
            if (game == null) return false;
            if (game.version > SaveGame.CurrentVersion)
            {
                Debug.LogError($"[Save] Slot {slot} was written by a newer save version ({game.version}).");
                return false;
            }
            foreach (var e in game.entries)
                if (_saveables.TryGetValue(e.key, out var s)) s.RestoreState(e.json);
            return true;
        }

        public bool Exists(int slot) => _storage.Exists(SlotName(slot));
        public void Delete(int slot) => _storage.Delete(SlotName(slot));
        static string SlotName(int slot) => $"slot_{slot}.json";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Install() => ServiceInstallers.Add(_ =>
            ServiceLocator.Register<ISaveService>(new SaveManager(new FileSaveStorage(Path.Combine(Application.persistentDataPath, "Saves")))));
    }

    public interface ISaveStorage
    {
        void Write(string name, string content);
        bool TryRead(string name, out string content);
        bool Exists(string name);
        void Delete(string name);
    }

    public sealed class FileSaveStorage : ISaveStorage
    {
        readonly string _directory;
        public FileSaveStorage(string directory) => _directory = directory;

        public void Write(string name, string content)
        {
            Directory.CreateDirectory(_directory);
            var path = Path.Combine(_directory, name);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, content);
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
            else File.Move(tmp, path);
        }

        public bool TryRead(string name, out string content)
        {
            var path = Path.Combine(_directory, name);
            if (!File.Exists(path)) { content = null; return false; }
            content = File.ReadAllText(path);
            return true;
        }

        public bool Exists(string name) => File.Exists(Path.Combine(_directory, name));
        public void Delete(string name)
        {
            var path = Path.Combine(_directory, name);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
