using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace Glacier
{
    internal static class RecentApps
    {
        private const string Key = @"Software\GlacierDesktop";
        private const string Value = "RecentAppsV1";
        private const int Limit = 14;
        private static readonly object Gate = new object();
        private static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;

        private static bool Valid(string id)
        {
            return !String.IsNullOrWhiteSpace(id) && id.IndexOf('\0') < 0;
        }

        private static bool Eligible(Entry e)
        {
            return e != null && e.IsApp && !e.IsUninstaller && Valid(e.Path);
        }

        // Registry data is only an ordered list of lookup keys. Never turn a
        // stored path into a command or a new Entry. Use the live catalog only.
        internal static List<Entry> Resolve(Groups data, IEnumerable<string> paths)
        {
            var result = new List<Entry>(Limit);
            if (data == null || data.All == null || paths == null) return result;
            var available = new Dictionary<string, Entry>(Same);
            foreach (Entry item in data.All)
                if (Eligible(item) && !available.ContainsKey(item.Path))
                    available.Add(item.Path, item);
            foreach (string id in paths)
            {
                Entry item;
                if (!Valid(id) || !available.TryGetValue(id, out item)) continue;
                available.Remove(id);
                result.Add(item);
                if (result.Count == Limit) break;
            }
            return result;
        }

        internal static string[] Insert(Entry app, IEnumerable<string> paths)
        {
            var result = new List<string>(Limit);
            var seen = new HashSet<string>(Same);
            if (Eligible(app))
            {
                seen.Add(app.Path);
                result.Add(app.Path);
            }
            if (paths != null)
                foreach (string id in paths)
                {
                    if (!Valid(id) || !seen.Add(id)) continue;
                    result.Add(id);
                    if (result.Count == Limit) break;
                }
            return result.ToArray();
        }

        private static string[] ReadIds(RegistryKey key)
        {
            return key == null ? null : key.GetValue(Value, null,
                RegistryValueOptions.DoNotExpandEnvironmentNames) as string[];
        }

        internal static List<Entry> Read(Groups data)
        {
            try
            {
                string[] ids;
                lock (Gate)
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Key, false))
                        ids = ReadIds(key);
                return Resolve(data, ids);
            }
            catch (Exception) { return new List<Entry>(); }
        }

        // Called only after an explicit, successful launch from this app.
        // Store no command arguments, document history or timestamps.
        internal static void Remember(Entry item)
        {
            if (!Eligible(item)) return;
            try
            {
                lock (Gate)
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Key))
                        if (key != null)
                            key.SetValue(Value, Insert(item, ReadIds(key)), RegistryValueKind.MultiString);
            }
            catch (Exception) { /* Optional history must not interrupt launch. */ }
        }

        internal static void Clear()
        {
            try
            {
                lock (Gate)
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Key, true))
                        if (key != null) key.DeleteValue(Value, false);
            }
            catch (Exception) { /* Leave the other preferences untouched. */ }
        }
    }
}
