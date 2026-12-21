using System;
using System.Runtime.InteropServices;

namespace Achunter.Core.Steam
{
    // Steam'in C++ arayuzlerini x64 cagirma kuraliyla temsil eden delegate'ler.
    // C++ "bool" 1 bayttir; bu yuzden donus ve cikti degerleri "byte" olarak alinir.
    internal static class SteamDelegates
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate IntPtr CreateInterfaceFn(IntPtr name, out int returnCode);

        // --- IClientEngine ---
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate uint CreateSteamPipeFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte ReleaseSteamPipeFn(IntPtr self, uint pipe);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate uint ConnectToGlobalUserFn(IntPtr self, uint pipe);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void ReleaseUserFn(IntPtr self, uint pipe, uint user);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void RunFrameFn(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate IntPtr GetIClientUserStatsFn(IntPtr self, uint user, uint pipe, IntPtr version);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate IntPtr GetIClientUserFn(IntPtr self, uint user, uint pipe);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate uint GetSubscribedAppsFn(IntPtr self, IntPtr appList, uint count, byte addAll);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte SetAppIdFn(IntPtr self, uint appId);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate IntPtr GetISteamAppsFn(IntPtr self, uint user, uint pipe, IntPtr version);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate IntPtr GetISteamUtilsFn(IntPtr self, uint pipe, IntPtr version);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte GetImageSizeFn(IntPtr self, int image, out uint width, out uint height);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte GetImageRGBAFn(IntPtr self, int image, IntPtr dest, int destSize);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate int GetAchievementIconFn(IntPtr self, UIntPtr game, IntPtr name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate ulong RequestUserStatsFn(IntPtr self, ulong steamId, UIntPtr game);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte GetUserAchievementFn(IntPtr self, ulong steamId, UIntPtr game, IntPtr name, out byte achieved, out uint unlockTime);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate int GetAppDataFn(IntPtr self, uint appId, IntPtr key, IntPtr buffer, int size);

        // --- IClientUserStatsMap ---
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate uint GetNumAchievementsFn(IntPtr self, UIntPtr game);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate IntPtr GetAchievementNameFn(IntPtr self, UIntPtr game, uint index);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte RequestCurrentStatsFn(IntPtr self, UIntPtr game, uint extra);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte GetAchievementFn(IntPtr self, UIntPtr game, IntPtr name, out byte achieved, out uint unlockTime);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte SetAchievementFn(IntPtr self, UIntPtr game, IntPtr name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte ClearAchievementFn(IntPtr self, UIntPtr game, IntPtr name);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte StoreStatsFn(IntPtr self, UIntPtr game);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte GetStatIntFn(IntPtr self, UIntPtr game, IntPtr name, out int value);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte GetStatFloatFn(IntPtr self, UIntPtr game, IntPtr name, out float value);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte SetStatIntFn(IntPtr self, UIntPtr game, IntPtr name, int value);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte SetStatFloatFn(IntPtr self, UIntPtr game, IntPtr name, float value);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate uint GetNumAchievedAchievementsFn(IntPtr self, UIntPtr game);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate ulong RequestGlobalAchievementPercentagesFn(IntPtr self, UIntPtr game);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte GetAchievementAchievedPercentFn(IntPtr self, UIntPtr game, IntPtr name, out float percent);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte ResetAllStatsFn(IntPtr self, UIntPtr game, byte achievementsToo);

        // --- callback'ler ---
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte BGetCallbackFn(uint pipe, out CallbackMsg msg, out int call);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void FreeLastCallbackFn(uint pipe);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate byte GetAPICallResultFn(uint pipe, ulong call, IntPtr result, int size, int expectedCallback, out byte failed);
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CallbackMsg
    {
        public uint User;
        public int Id;
        public IntPtr ParamPtr;
        public int ParamSize;
    }
}
