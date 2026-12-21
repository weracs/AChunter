using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Achunter.Core.Steam
{
    /// <summary>
    /// IClientUserStatsMap: app id'si parametre olarak verilen, oyunu baslatmaya
    /// gerek birakmayan istatistik/basarim arayuzu. Metodlar calisma aninda
    /// vtable stub'larindaki isimlerden bulunur (Steam guncellemelerine dayaniklilik).
    /// </summary>
    public sealed class StatsMap : IDisposable
    {
        private sealed class Binding
        {
            public int Slot;
            public bool GameById; // true: CGameID*, false: AppId (deger)
            public Delegate Fn;
        }

        private const int SearchRadius = 16;
        private readonly IntPtr _ptr;
        private readonly Dictionary<string, Binding> _bindings = new Dictionary<string, Binding>(StringComparer.Ordinal);
        private readonly List<string> _log = new List<string>();

        public StatsMap(IntPtr ptr)
        {
            _ptr = ptr;
            ResolveAll();
        }

        public IList<string> Log { get { return _log; } }

        public bool Has(string method)
        {
            return _bindings.ContainsKey(method);
        }

        private void ResolveAll()
        {
            Bind("GetNumAchievements", 3);
            Bind("RequestCurrentStats", 5);
            BindOverloadPair("GetStat", 7, "GetStatFloat", "GetStatInt");
            BindOverloadPair("SetStat", 9, "SetStatFloat", "SetStatInt");
            Bind("GetAchievement", 12);
            Bind("SetAchievement", 13);
            Bind("ClearAchievement", 14);
            Bind("StoreStats", 16);
            Bind("RequestUserStats", 23);
            Bind("GetUserAchievement", 26);
            Bind("ResetAllStats", 28);
            Bind("GetNumAchievedAchievements", 41);
            Bind("RequestGlobalAchievementPercentages", 44);
            Bind("GetAchievementAchievedPercent", 47);
            BindAchievementName();
            BindIcon();
        }

        /// <summary>Basarim ikonu tutamacini almak icin GetAchievementIcon (imza: app, ad).</summary>
        private void BindIcon()
        {
            IntPtr vtable = Marshal.ReadIntPtr(_ptr);
            List<int> slots = VTableProbe.FindAllSlotsByName(vtable, 96, "GetAchievementIcon");
            foreach (int slot in slots)
            {
                ArgShape shape = VTableProbe.GetArgShape(vtable, slot);
                bool gameById;
                if (shape != null && shape.Widths.Count == 2 && TryGameArg(shape, out gameById))
                {
                    _bindings["GetAchievementIcon"] = new Binding { Slot = slot, GameById = gameById };
                    _log.Add("GetAchievementIcon: slot " + slot);
                    return;
                }
            }
            _log.Add("GetAchievementIcon: bulunamadi");
        }

        /// <summary>Basarim adlarini indeksten okumak icin GetAchievementName (imza: app, indeks).</summary>
        private void BindAchievementName()
        {
            IntPtr vtable = Marshal.ReadIntPtr(_ptr);
            List<int> slots = VTableProbe.FindAllSlotsByName(vtable, 96, "GetAchievementName");
            foreach (int slot in slots)
            {
                ArgShape shape = VTableProbe.GetArgShape(vtable, slot);
                bool gameById;
                if (shape != null && shape.Widths.Count >= 3 && TryGameArg(shape, out gameById) && shape.Widths[1] == 4)
                {
                    _bindings["GetAchievementName"] = new Binding { Slot = slot, GameById = gameById };
                    _log.Add("GetAchievementName: slot " + slot);
                    return;
                }
            }
            _log.Add("GetAchievementName: bulunamadi");
        }

        private void Bind(string method, int expectedSlot)
        {
            IntPtr vtable = Marshal.ReadIntPtr(_ptr);
            int slot = VTableProbe.FindSlotByName(vtable, expectedSlot, SearchRadius, method);
            if (slot < 0)
            {
                _log.Add(method + ": bulunamadi");
                return;
            }
            ArgShape shape = VTableProbe.GetArgShape(vtable, slot);
            bool gameById;
            if (!TryGameArg(shape, out gameById))
            {
                _log.Add(method + ": imza taninmadi (slot " + slot + ")");
                return;
            }
            _bindings[method] = new Binding { Slot = slot, GameById = gameById };
            _log.Add(method + ": slot " + slot + ", oyun argumani " + (gameById ? "CGameID*" : "AppId"));
        }

        private void BindOverloadPair(string name, int expectedSlot, string floatKey, string intKey)
        {
            IntPtr vtable = Marshal.ReadIntPtr(_ptr);
            List<int> slots = VTableProbe.FindAllSlotsByName(vtable, 64, name);
            int best = -1;
            int bestDistance = int.MaxValue;
            for (int i = 0; i + 1 < slots.Count; i++)
            {
                if (slots[i + 1] != slots[i] + 1)
                    continue;
                int distance = Math.Abs(slots[i] - expectedSlot);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            if (best < 0)
            {
                _log.Add(name + ": asiri yuklemeler bulunamadi");
                return;
            }
            int first = slots[best];
            // MSVC asiri yuklemeleri ters bildirim sirasiyla dizer: Windows'ta
            // ilk slot float, ikinci slot int32'dir.
            BindAt(floatKey, first);
            BindAt(intKey, first + 1);
            _log.Add(name + ": cift slot " + first + "/" + (first + 1));
        }

        private void BindAt(string method, int slot)
        {
            IntPtr vtable = Marshal.ReadIntPtr(_ptr);
            ArgShape shape = VTableProbe.GetArgShape(vtable, slot);
            bool gameById;
            if (!TryGameArg(shape, out gameById))
            {
                _log.Add(method + ": imza taninmadi (slot " + slot + ")");
                return;
            }
            _bindings[method] = new Binding { Slot = slot, GameById = gameById };
        }

        private static bool TryGameArg(ArgShape shape, out bool gameById)
        {
            gameById = false;
            if (shape == null || shape.Widths.Count < 2)
                return false;
            uint first = shape.Widths[0];
            uint last = shape.Widths[shape.Widths.Count - 1];
            if (last != 4)
                return false;
            if (first == 4)
            {
                gameById = false;
                return true;
            }
            if (first == 8 && shape.FirstByRef)
            {
                gameById = true;
                return true;
            }
            return false;
        }

        private T Fn<T>(string method) where T : class
        {
            Binding b;
            if (!_bindings.TryGetValue(method, out b))
                return null;
            if (b.Fn == null)
            {
                IntPtr fn = VTableProbe.Func(_ptr, b.Slot);
                if (fn == IntPtr.Zero)
                    return null;
                b.Fn = Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
            }
            return b.Fn as T;
        }

        private UIntPtr EncodeGame(string method, uint appId, out IntPtr buffer)
        {
            buffer = IntPtr.Zero;
            Binding b = _bindings[method];
            if (!b.GameById)
                return new UIntPtr(appId);
            buffer = Marshal.AllocHGlobal(8);
            Marshal.WriteInt32(buffer, 0, unchecked((int)appId));
            Marshal.WriteInt32(buffer, 4, 0);
            return new UIntPtr(unchecked((ulong)buffer.ToInt64()));
        }

        private static void FreeGame(IntPtr buffer)
        {
            if (buffer != IntPtr.Zero)
                Marshal.FreeHGlobal(buffer);
        }

        private static IntPtr Ansi(string s)
        {
            return Marshal.StringToHGlobalAnsi(s);
        }

        public uint GetNumAchievements(uint appId)
        {
            SteamDelegates.GetNumAchievementsFn fn = Fn<SteamDelegates.GetNumAchievementsFn>("GetNumAchievements");
            if (fn == null)
                return 0;
            IntPtr game;
            UIntPtr g = EncodeGame("GetNumAchievements", appId, out game);
            try { return fn(_ptr, g); }
            finally { FreeGame(game); }
        }

        public string GetAchievementName(uint appId, uint index)
        {
            SteamDelegates.GetAchievementNameFn fn = Fn<SteamDelegates.GetAchievementNameFn>("GetAchievementName");
            if (fn == null)
                return null;
            IntPtr game;
            UIntPtr g = EncodeGame("GetAchievementName", appId, out game);
            try
            {
                IntPtr p = fn(_ptr, g, index);
                return p == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(p);
            }
            finally { FreeGame(game); }
        }

        /// <summary>Basarim ikonu icin Steam goruntu tutamaci (0 = yok).</summary>
        public int GetAchievementIcon(uint appId, string apiName)
        {
            SteamDelegates.GetAchievementIconFn fn = Fn<SteamDelegates.GetAchievementIconFn>("GetAchievementIcon");
            if (fn == null)
                return 0;
            IntPtr game;
            UIntPtr g = EncodeGame("GetAchievementIcon", appId, out game);
            IntPtr name = Ansi(apiName);
            try { return fn(_ptr, g, name); }
            finally { FreeGame(game); Marshal.FreeHGlobal(name); }
        }

        /// <summary>Baska bir kullanicinin istatistiklerini ister (SteamAPICall_t).</summary>
        public ulong RequestUserStats(ulong steamId, uint appId)
        {
            SteamDelegates.RequestUserStatsFn fn = Fn<SteamDelegates.RequestUserStatsFn>("RequestUserStats");
            if (fn == null)
                return 0;
            IntPtr game;
            UIntPtr g = EncodeGame("RequestUserStats", appId, out game);
            try { return fn(_ptr, steamId, g); }
            finally { FreeGame(game); }
        }

        /// <summary>Baska bir kullanicinin basarim durumu (istek sonrasi).</summary>
        public bool GetUserAchievement(ulong steamId, uint appId, string apiName, out bool achieved, out uint unlockTime)
        {
            achieved = false;
            unlockTime = 0;
            SteamDelegates.GetUserAchievementFn fn = Fn<SteamDelegates.GetUserAchievementFn>("GetUserAchievement");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("GetUserAchievement", appId, out game);
            IntPtr name = Ansi(apiName);
            try
            {
                byte a;
                uint t;
                bool ok = fn(_ptr, steamId, g, name, out a, out t) != 0;
                achieved = a != 0;
                unlockTime = t;
                return ok;
            }
            finally { FreeGame(game); Marshal.FreeHGlobal(name); }
        }

        public bool RequestCurrentStats(uint appId)
        {
            SteamDelegates.RequestCurrentStatsFn fn = Fn<SteamDelegates.RequestCurrentStatsFn>("RequestCurrentStats");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("RequestCurrentStats", appId, out game);
            try { return fn(_ptr, g, 0) != 0; }
            finally { FreeGame(game); }
        }

        public bool GetAchievement(uint appId, string apiName, out bool achieved, out uint unlockTime)
        {
            achieved = false;
            unlockTime = 0;
            SteamDelegates.GetAchievementFn fn = Fn<SteamDelegates.GetAchievementFn>("GetAchievement");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("GetAchievement", appId, out game);
            IntPtr name = Ansi(apiName);
            try
            {
                byte a;
                uint t;
                bool ok = fn(_ptr, g, name, out a, out t) != 0;
                achieved = a != 0;
                unlockTime = t;
                return ok;
            }
            finally
            {
                FreeGame(game);
                Marshal.FreeHGlobal(name);
            }
        }

        public bool SetAchievement(uint appId, string apiName)
        {
            SteamDelegates.SetAchievementFn fn = Fn<SteamDelegates.SetAchievementFn>("SetAchievement");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("SetAchievement", appId, out game);
            IntPtr name = Ansi(apiName);
            try { return fn(_ptr, g, name) != 0; }
            finally { FreeGame(game); Marshal.FreeHGlobal(name); }
        }

        public bool ClearAchievement(uint appId, string apiName)
        {
            SteamDelegates.ClearAchievementFn fn = Fn<SteamDelegates.ClearAchievementFn>("ClearAchievement");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("ClearAchievement", appId, out game);
            IntPtr name = Ansi(apiName);
            try { return fn(_ptr, g, name) != 0; }
            finally { FreeGame(game); Marshal.FreeHGlobal(name); }
        }

        public bool StoreStats(uint appId)
        {
            SteamDelegates.StoreStatsFn fn = Fn<SteamDelegates.StoreStatsFn>("StoreStats");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("StoreStats", appId, out game);
            try { return fn(_ptr, g) != 0; }
            finally { FreeGame(game); }
        }

        public bool GetStatInt(uint appId, string name, out int value)
        {
            value = 0;
            SteamDelegates.GetStatIntFn fn = Fn<SteamDelegates.GetStatIntFn>("GetStatInt");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("GetStatInt", appId, out game);
            IntPtr namePtr = Ansi(name);
            try
            {
                int v;
                bool ok = fn(_ptr, g, namePtr, out v) != 0;
                value = v;
                return ok;
            }
            finally { FreeGame(game); Marshal.FreeHGlobal(namePtr); }
        }

        public bool GetStatFloat(uint appId, string name, out float value)
        {
            value = 0;
            SteamDelegates.GetStatFloatFn fn = Fn<SteamDelegates.GetStatFloatFn>("GetStatFloat");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("GetStatFloat", appId, out game);
            IntPtr namePtr = Ansi(name);
            try
            {
                float v;
                bool ok = fn(_ptr, g, namePtr, out v) != 0;
                value = v;
                return ok;
            }
            finally { FreeGame(game); Marshal.FreeHGlobal(namePtr); }
        }

        public bool SetStatInt(uint appId, string name, int value)
        {
            SteamDelegates.SetStatIntFn fn = Fn<SteamDelegates.SetStatIntFn>("SetStatInt");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("SetStatInt", appId, out game);
            IntPtr namePtr = Ansi(name);
            try { return fn(_ptr, g, namePtr, value) != 0; }
            finally { FreeGame(game); Marshal.FreeHGlobal(namePtr); }
        }

        public bool SetStatFloat(uint appId, string name, float value)
        {
            SteamDelegates.SetStatFloatFn fn = Fn<SteamDelegates.SetStatFloatFn>("SetStatFloat");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("SetStatFloat", appId, out game);
            IntPtr namePtr = Ansi(name);
            try { return fn(_ptr, g, namePtr, value) != 0; }
            finally { FreeGame(game); Marshal.FreeHGlobal(namePtr); }
        }

        public uint GetNumAchievedAchievements(uint appId)
        {
            SteamDelegates.GetNumAchievedAchievementsFn fn = Fn<SteamDelegates.GetNumAchievedAchievementsFn>("GetNumAchievedAchievements");
            if (fn == null)
                return 0;
            IntPtr game;
            UIntPtr g = EncodeGame("GetNumAchievedAchievements", appId, out game);
            try { return fn(_ptr, g); }
            finally { FreeGame(game); }
        }

        public ulong RequestGlobalAchievementPercentages(uint appId)
        {
            SteamDelegates.RequestGlobalAchievementPercentagesFn fn = Fn<SteamDelegates.RequestGlobalAchievementPercentagesFn>("RequestGlobalAchievementPercentages");
            if (fn == null)
                return 0;
            IntPtr game;
            UIntPtr g = EncodeGame("RequestGlobalAchievementPercentages", appId, out game);
            try { return fn(_ptr, g); }
            finally { FreeGame(game); }
        }

        public bool GetAchievementAchievedPercent(uint appId, string apiName, out float percent)
        {
            percent = 0;
            SteamDelegates.GetAchievementAchievedPercentFn fn = Fn<SteamDelegates.GetAchievementAchievedPercentFn>("GetAchievementAchievedPercent");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("GetAchievementAchievedPercent", appId, out game);
            IntPtr namePtr = Ansi(apiName);
            try
            {
                float p;
                bool ok = fn(_ptr, g, namePtr, out p) != 0;
                percent = p;
                return ok;
            }
            finally { FreeGame(game); Marshal.FreeHGlobal(namePtr); }
        }

        public bool ResetAllStats(uint appId, bool achievementsToo)
        {
            SteamDelegates.ResetAllStatsFn fn = Fn<SteamDelegates.ResetAllStatsFn>("ResetAllStats");
            if (fn == null)
                return false;
            IntPtr game;
            UIntPtr g = EncodeGame("ResetAllStats", appId, out game);
            try { return fn(_ptr, g, achievementsToo ? (byte)1 : (byte)0) != 0; }
            finally { FreeGame(game); }
        }

        public void Dispose()
        {
        }
    }
}
