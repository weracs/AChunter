using System;
using System.IO;
using System.Runtime.InteropServices;
using Achunter.Core.Native;

namespace Achunter.Core.Steam
{
    public sealed class SteamException : Exception
    {
        public SteamException(string message) : base(message) { }
        public SteamException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Calisan Steam istemcisine steamclient64.dll uzerinden baglanir.
    /// Oyunu calistirmaya veya steam_api.dll'e gerek yoktur.
    /// </summary>
    public sealed class SteamConnection : IDisposable
    {
        private const string EngineInterface = "CLIENTENGINE_INTERFACE_VERSION005";
        private static readonly string[] StatsInterfaceVersions =
        {
            "STEAMUSERSTATS_INTERFACE_VERSION013",
            "STEAMUSERSTATS_INTERFACE_VERSION012",
            "STEAMUSERSTATS_INTERFACE_VERSION011"
        };

        // IClientEngine vtable slotlari (SamRewritten'in dogruladigi duzen)
        private const int SlotCreateSteamPipe = 0;
        private const int SlotReleaseSteamPipe = 1;
        private const int SlotConnectToGlobalUser = 3;
        private const int SlotReleaseUser = 6;
        private const int SlotGetIClientUser = 8;
        private const int SlotRunFrame = 19;
        private const int SlotGetIClientUserStats = 21;

        // ISteamClient vtable slotlari
        private const int SlotSteamClientGetISteamUtils = 9;
        private const int SlotSteamClientGetISteamApps = 15;

        // ISteamUtils vtable slotlari
        private const int SlotUtilsGetImageSize = 5;
        private const int SlotUtilsGetImageRGBA = 6;

        // IClientUser: GetSubscribedApps (Steam metodlari kaydirabildigi icin isimle aranir)
        private const int SlotGetSubscribedApps = 182;
        private const int SlotSearchRadius = 16;
        private const uint MaxSubscribedApps = 1 << 20;

        private IntPtr _library;
        private IntPtr _engine;
        private uint _pipe;
        private uint _user;
        private bool _connected;
        private IntPtr _clientUser;
        private IntPtr _steamClient;
        private IntPtr _steamApps001;
        private IntPtr _steamUtils;
        private int _idleSlot = -2;
        private SteamDelegates.RunFrameFn _runFrame;
        private SteamDelegates.ReleaseUserFn _releaseUser;
        private SteamDelegates.ReleaseSteamPipeFn _releasePipe;
        private StatsMap _stats;

        public uint Pipe { get { return _pipe; } }
        public uint User { get { return _user; } }
        public StatsMap Stats { get { return _stats; } }
        public string SteamPath { get; private set; }

        public static SteamConnection Connect(string steamPath)
        {
            SteamConnection c = new SteamConnection();
            c.SteamPath = steamPath;
            try
            {
                c.Open();
                return c;
            }
            catch
            {
                c.Dispose();
                throw;
            }
        }

        private void Open()
        {
            if (IntPtr.Size != 8)
                throw new SteamException("ACHunter can only connect to Steam from a 64-bit process.");

            if (string.IsNullOrEmpty(SteamPath))
                throw new SteamException("Steam installation not found.");

            string dll = SteamLocator.FindSteamClientDll(SteamPath);
            if (dll == null)
                throw new SteamException("steamclient64.dll not found: " + SteamPath);

            _library = NativeMethods.LoadLibraryExW(dll, IntPtr.Zero, NativeMethods.LOAD_WITH_ALTERED_SEARCH_PATH);
            if (_library == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                throw new SteamException("steamclient64.dll could not be loaded (error " + err + "): " + dll);
            }

            IntPtr enginePtr = CreateInterface(EngineInterface);
            if (enginePtr == IntPtr.Zero)
                enginePtr = CreateInterface("CLIENTENGINE_INTERFACE_VERSION");
            if (enginePtr == IntPtr.Zero)
                enginePtr = CreateInterface("SteamClient020");
            if (enginePtr == IntPtr.Zero)
                throw new SteamException("Could not create the IClientEngine interface. Is Steam running?");

            _engine = enginePtr;

            SteamDelegates.CreateSteamPipeFn createPipe = BindEngine<SteamDelegates.CreateSteamPipeFn>(SlotCreateSteamPipe);
            SteamDelegates.ConnectToGlobalUserFn connectUser = BindEngine<SteamDelegates.ConnectToGlobalUserFn>(SlotConnectToGlobalUser);
            _releaseUser = BindEngine<SteamDelegates.ReleaseUserFn>(SlotReleaseUser);
            _runFrame = BindEngine<SteamDelegates.RunFrameFn>(SlotRunFrame);
            _releasePipe = BindEngine<SteamDelegates.ReleaseSteamPipeFn>(SlotReleaseSteamPipe);

            _pipe = createPipe(_engine);
            if (_pipe == 0)
                throw new SteamException("Could not create a Steam pipe. Is Steam running?");

            _user = connectUser(_engine, _pipe);
            if (_user == 0)
                throw new SteamException("Could not connect to the Steam user. Is Steam signed in?");

            _connected = true;

            IntPtr versionPtr = Marshal.StringToHGlobalAnsi(StatsInterfaceVersions[0]);
            IntPtr statsPtr = IntPtr.Zero;
            try
            {
                SteamDelegates.GetIClientUserStatsFn getStats =
                    BindEngine<SteamDelegates.GetIClientUserStatsFn>(SlotGetIClientUserStats);
                for (int i = 0; i < StatsInterfaceVersions.Length && statsPtr == IntPtr.Zero; i++)
                {
                    if (i > 0)
                    {
                        Marshal.FreeHGlobal(versionPtr);
                        versionPtr = Marshal.StringToHGlobalAnsi(StatsInterfaceVersions[i]);
                    }
                    statsPtr = getStats(_engine, _user, _pipe, versionPtr);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(versionPtr);
            }

            if (statsPtr == IntPtr.Zero)
                throw new SteamException("Could not obtain the IClientUserStatsMap interface.");

            _stats = new StatsMap(statsPtr);
            SetupAppEnumeration();
        }

        /// <summary>Kutuphane listesi ve uygulama adlari icin ek arayuzler (en iyi caba).</summary>
        private void SetupAppEnumeration()
        {
            try
            {
                SteamDelegates.GetIClientUserFn getUser = BindEngine<SteamDelegates.GetIClientUserFn>(SlotGetIClientUser);
                _clientUser = getUser(_engine, _user, _pipe);
            }
            catch
            {
                _clientUser = IntPtr.Zero;
            }

            try
            {
                _steamClient = CreateInterface("SteamClient020");
                if (_steamClient == IntPtr.Zero)
                    _steamClient = CreateInterface("SteamClient019");
                if (_steamClient == IntPtr.Zero)
                    return;

                IntPtr fnPtr = VTableProbe.Func(_steamClient, SlotSteamClientGetISteamApps);
                if (fnPtr == IntPtr.Zero)
                    return;
                SteamDelegates.GetISteamAppsFn getApps =
                    (SteamDelegates.GetISteamAppsFn)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(SteamDelegates.GetISteamAppsFn));

                IntPtr version = Marshal.StringToHGlobalAnsi("STEAMAPPS_INTERFACE_VERSION001");
                try
                {
                    _steamApps001 = getApps(_steamClient, _user, _pipe, version);
                }
                finally
                {
                    Marshal.FreeHGlobal(version);
                }
            }
            catch
            {
                _steamApps001 = IntPtr.Zero;
            }

            try
            {
                if (_steamClient == IntPtr.Zero)
                    return;
                IntPtr fnPtr = VTableProbe.Func(_steamClient, SlotSteamClientGetISteamUtils);
                if (fnPtr == IntPtr.Zero)
                    return;
                SteamDelegates.GetISteamUtilsFn getUtils =
                    (SteamDelegates.GetISteamUtilsFn)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(SteamDelegates.GetISteamUtilsFn));
                IntPtr version = Marshal.StringToHGlobalAnsi("SteamUtils010");
                try
                {
                    _steamUtils = getUtils(_steamClient, _pipe, version);
                }
                finally
                {
                    Marshal.FreeHGlobal(version);
                }
            }
            catch
            {
                _steamUtils = IntPtr.Zero;
            }
        }

        /// <summary>Kullanicinin abone oldugu tum app id'leri (satin alinan, kiralanan, aile paylasimi...).</summary>
        public uint[] ListOwnedApps()
        {
            if (_clientUser == IntPtr.Zero)
                return new uint[0];

            IntPtr vtable = Marshal.ReadIntPtr(_clientUser);
            int slot = VTableProbe.FindSlotByName(vtable, SlotGetSubscribedApps, SlotSearchRadius, "GetSubscribedApps");
            if (slot < 0)
                slot = SlotGetSubscribedApps;
            IntPtr fnPtr = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
            if (fnPtr == IntPtr.Zero)
                return new uint[0];

            SteamDelegates.GetSubscribedAppsFn fn =
                (SteamDelegates.GetSubscribedAppsFn)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(SteamDelegates.GetSubscribedAppsFn));

            uint count = fn(_clientUser, IntPtr.Zero, 0, 0);
            if (count == 0 || count > MaxSubscribedApps)
                return new uint[0];

            IntPtr buffer = Marshal.AllocHGlobal((int)count * 4);
            try
            {
                uint written = fn(_clientUser, buffer, count, 0);
                if (written == 0 || written > count)
                    return new uint[0];
                uint[] result = new uint[written];
                for (int i = 0; i < written; i++)
                    result[i] = unchecked((uint)Marshal.ReadInt32(buffer, i * 4));
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        /// <summary>
        /// Steam'i bir uygulamayi oynuyormus gibi gosterir (0 = kapat).
        /// IClientUser uzerindeki SetAppID metodu isimle bulunur; bulunamazsa false.
        /// </summary>
        public bool SetIdleApp(uint appId)
        {
            if (_clientUser == IntPtr.Zero)
                return false;
            if (_idleSlot == -2)
            {
                IntPtr vtable = Marshal.ReadIntPtr(_clientUser);
                int slot = VTableProbe.FindSlotByName(vtable, 200, 200, "SetAppID");
                if (slot < 0)
                    slot = VTableProbe.FindSlotByName(vtable, 200, 200, "SetAppId");
                _idleSlot = slot;
            }
            if (_idleSlot < 0)
                return false;
            IntPtr fnPtr = Marshal.ReadIntPtr(Marshal.ReadIntPtr(_clientUser), _idleSlot * IntPtr.Size);
            if (fnPtr == IntPtr.Zero)
                return false;
            SteamDelegates.SetAppIdFn fn =
                (SteamDelegates.SetAppIdFn)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(SteamDelegates.SetAppIdFn));
            return fn(_clientUser, appId) != 0;
        }

        /// <summary>Bir uygulamanin Steam adi (ISteamApps001). Bulunamazsa null.</summary>
        public string GetAppName(uint appId)
        {
            if (_steamApps001 == IntPtr.Zero)
                return null;
            IntPtr fnPtr = VTableProbe.Func(_steamApps001, 0);
            if (fnPtr == IntPtr.Zero)
                return null;

            SteamDelegates.GetAppDataFn fn =
                (SteamDelegates.GetAppDataFn)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(SteamDelegates.GetAppDataFn));

            IntPtr key = Marshal.StringToHGlobalAnsi("name");
            IntPtr buffer = Marshal.AllocHGlobal(1024);
            try
            {
                int written = fn(_steamApps001, appId, key, buffer, 1024);
                if (written <= 0)
                    return null;
                // Steam bu dizeleri UTF-8 dondurur; ANSI kod sayfasi bozuk karakter uretir.
                int length = 0;
                while (length < 1024 && Marshal.ReadByte(buffer, length) != 0)
                    length++;
                byte[] bytes = new byte[length];
                if (length > 0)
                    Marshal.Copy(buffer, bytes, 0, length);
                return System.Text.Encoding.UTF8.GetString(bytes);
            }
            finally
            {
                Marshal.FreeHGlobal(key);
                Marshal.FreeHGlobal(buffer);
            }
        }

        private T BindEngine<T>(int slot) where T : class
        {
            IntPtr fn = VTableProbe.Func(_engine, slot);
            if (fn == IntPtr.Zero)
                throw new SteamException("IClientEngine method not found (slot " + slot + ").");
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        private IntPtr CreateInterface(string name)
        {
            IntPtr proc = NativeMethods.GetProcAddress(_library, "CreateInterface");
            if (proc == IntPtr.Zero)
                throw new SteamException("CreateInterface is not exported.");
            SteamDelegates.CreateInterfaceFn fn =
                (SteamDelegates.CreateInterfaceFn)Marshal.GetDelegateForFunctionPointer(proc, typeof(SteamDelegates.CreateInterfaceFn));

            IntPtr namePtr = Marshal.StringToHGlobalAnsi(name);
            try
            {
                int rc;
                IntPtr iface = fn(namePtr, out rc);
                if (iface == IntPtr.Zero || rc != 0)
                    return IntPtr.Zero;
                return iface;
            }
            finally
            {
                Marshal.FreeHGlobal(namePtr);
            }
        }

        public void RunFrame()
        {
            if (_runFrame != null && _engine != IntPtr.Zero)
                _runFrame(_engine);
        }

        internal IntPtr GetExport(string name)
        {
            if (_library == IntPtr.Zero)
                return IntPtr.Zero;
            return NativeMethods.GetProcAddress(_library, name);
        }

        /// <summary>Steam goruntu tutamacının boyutlari (ISteamUtils).</summary>
        public bool GetImageSize(int image, out uint width, out uint height)
        {
            width = 0;
            height = 0;
            if (_steamUtils == IntPtr.Zero)
                return false;
            IntPtr fnPtr = VTableProbe.Func(_steamUtils, SlotUtilsGetImageSize);
            if (fnPtr == IntPtr.Zero)
                return false;
            SteamDelegates.GetImageSizeFn fn =
                (SteamDelegates.GetImageSizeFn)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(SteamDelegates.GetImageSizeFn));
            uint w, h;
            bool ok = fn(_steamUtils, image, out w, out h) != 0;
            width = w;
            height = h;
            return ok;
        }

        /// <summary>Steam goruntu tutamacının RGBA piksel verisi (ISteamUtils).</summary>
        public bool GetImageRGBA(int image, byte[] data, int size)
        {
            if (_steamUtils == IntPtr.Zero || data == null || data.Length < size)
                return false;
            IntPtr fnPtr = VTableProbe.Func(_steamUtils, SlotUtilsGetImageRGBA);
            if (fnPtr == IntPtr.Zero)
                return false;
            SteamDelegates.GetImageRGBAFn fn =
                (SteamDelegates.GetImageRGBAFn)Marshal.GetDelegateForFunctionPointer(fnPtr, typeof(SteamDelegates.GetImageRGBAFn));
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                bool ok = fn(_steamUtils, image, buffer, size) != 0;
                if (ok)
                    Marshal.Copy(buffer, data, 0, size);
                return ok;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        /// <summary>
        /// Bir oyunun istatistik/basarim verisini yukler: RequestCurrentStats +
        /// UserStatsReceived callback'ini bekleme.
        /// </summary>
        public bool LoadApp(uint appId, int timeoutMs)
        {
            if (_stats == null)
                return false;
            _stats.RequestCurrentStats(appId);
            using (CallbackPump pump = CreateCallbackPump())
            {
                return pump.WaitForUserStatsReceived(appId, timeoutMs);
            }
        }

        public CallbackPump CreateCallbackPump()
        {
            return new CallbackPump(this);
        }

        internal SteamDelegates.BGetCallbackFn BindGetCallback(IntPtr proc)
        {
            return (SteamDelegates.BGetCallbackFn)Marshal.GetDelegateForFunctionPointer(proc, typeof(SteamDelegates.BGetCallbackFn));
        }

        public void Dispose()
        {
            try
            {
                if (_stats != null)
                {
                    _stats.Dispose();
                    _stats = null;
                }
                if (_connected && _releaseUser != null && _engine != IntPtr.Zero)
                {
                    _releaseUser(_engine, _pipe, _user);
                    _connected = false;
                }
                if (_pipe != 0 && _releasePipe != null && _engine != IntPtr.Zero)
                {
                    _releasePipe(_engine, _pipe);
                    _pipe = 0;
                }
            }
            catch { }
            finally
            {
                _engine = IntPtr.Zero;
                if (_library != IntPtr.Zero)
                {
                    NativeMethods.FreeLibrary(_library);
                    _library = IntPtr.Zero;
                }
            }
        }
    }
}
