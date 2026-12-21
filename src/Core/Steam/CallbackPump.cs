using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Achunter.Core.Steam
{
    /// <summary>Steam callback kuyrugunu okur ve beklenen olaylari bekler.</summary>
    public sealed class CallbackPump : IDisposable
    {
        public const int UserStatsReceived = 1101;
        public const int UserStatsStored = 1102;
        public const int AchievementStored = 1103;
        public const int GlobalAchievementPercentagesReady = 1110;
        public const int SteamAPICallCompleted = 703;

        private const int EResultOK = 1;

        private readonly SteamConnection _conn;
        private readonly SteamDelegates.BGetCallbackFn _get;
        private readonly SteamDelegates.FreeLastCallbackFn _free;

        public CallbackPump(SteamConnection conn)
        {
            _conn = conn;
            IntPtr getProc = conn.GetExport("Steam_BGetCallback");
            IntPtr freeProc = conn.GetExport("Steam_FreeLastCallback");
            if (getProc == IntPtr.Zero || freeProc == IntPtr.Zero)
                throw new SteamException("Callback fonksiyonlari ihracli degil.");
            _get = conn.BindGetCallback(getProc);
            _free = (SteamDelegates.FreeLastCallbackFn)Marshal.GetDelegateForFunctionPointer(
                freeProc, typeof(SteamDelegates.FreeLastCallbackFn));
        }

        public bool Get(out CallbackMsg msg)
        {
            int call;
            return _get(_conn.Pipe, out msg, out call) != 0;
        }

        public void FreeLast()
        {
            _free(_conn.Pipe);
        }

        /// <summary>
        /// Verilen callback turunden bir olay okur (yoksa false).
        /// Yuku: ilk 8 bayt oyun id'si, 8. bayttan itibaren EResult.
        /// Diger callback'ler atilir.
        /// </summary>
        public bool TryGetGameCallback(int callbackId, out uint appId, out int result)
        {
            CallbackMsg msg;
            while (Get(out msg))
            {
                bool matched = false;
                uint id = 0;
                int res = 0;
                try
                {
                    if (msg.Id == callbackId && msg.ParamPtr != IntPtr.Zero && msg.ParamSize >= 12)
                    {
                        ulong gameId = unchecked((ulong)Marshal.ReadInt64(msg.ParamPtr));
                        id = (uint)(gameId & 0xFFFFFFFF);
                        res = Marshal.ReadInt32(msg.ParamPtr, 8);
                        matched = true;
                    }
                }
                finally
                {
                    FreeLast();
                }
                if (matched)
                {
                    appId = id;
                    result = res;
                    return true;
                }
            }
            appId = 0;
            result = 0;
            return false;
        }

        /// <summary>
        /// Kuyruktaki bir UserStatsReceived olayini okur (yoksa false).
        /// Diger callback'ler atilir.
        /// </summary>
        public bool TryGetUserStatsReceived(out uint appId, out int result)
        {
            return TryGetGameCallback(UserStatsReceived, out appId, out result);
        }

        /// <summary>Global basarim yuzdelerinin hazir olmasini bekler (en iyi caba).</summary>
        public bool WaitForGlobalAchievementPercentages(uint appId, ulong callHandle, int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                _conn.RunFrame();
                uint id;
                int result;
                while (TryGetGameCallback(GlobalAchievementPercentagesReady, out id, out result))
                    return result == EResultOK;
                Thread.Sleep(15);
            }
            return false;
        }

        /// <summary>
        /// UserStatsReceived olayini bekler. Gelen diger callback'ler atilir.
        /// true: Steam basarim/istatistik verisini gonderde hazir.
        /// </summary>
        public bool WaitForUserStatsReceived(uint appId, int timeoutMs)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                _conn.RunFrame();
                uint id;
                int result;
                while (TryGetUserStatsReceived(out id, out result))
                {
                    if (id == appId)
                        return result == EResultOK;
                }
                Thread.Sleep(15);
            }
            return false;
        }

        /// <summary>Belirtilen sure boyunca Steam olay dongusunu calistirir.</summary>
        public void PumpFor(int milliseconds)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < milliseconds)
            {
                _conn.RunFrame();
                Drain();
                Thread.Sleep(15);
            }
        }

        /// <summary>Kuyrukta bekleyen callback'leri bosaltir.</summary>
        public int Drain()
        {
            int count = 0;
            CallbackMsg msg;
            while (Get(out msg))
            {
                count++;
                FreeLast();
            }
            return count;
        }

        public void Dispose()
        {
        }
    }
}
