using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Achunter.Core.Native;

namespace Achunter.Core.Steam
{
    /// <summary>Vtable uzerinden cagrilan bir metodun imza bilgisi.</summary>
    public sealed class ArgShape
    {
        /// <summary>Sabit genislikte serilestirilen her yazmanin bayt sayisi.</summary>
        public List<uint> Widths = new List<uint>();
        /// <summary>Ilk yazma bir isaretci argumani uzerinden okunuyor.</summary>
        public bool FirstByRef;
    }

    /// <summary>
    /// Steam'in IClient* arayuzlerinde metodlari isimlerine gore bulur.
    /// Her stub, arayuz adini ve kendi metod adini RIP-goreli "lea" ile yukler;
    /// Steam guncellemeleri slotlari kaydirdiginda bile isim yerinde kalir.
    /// </summary>
    public static class VTableProbe
    {
        private const int StubScanLen = 0x400;

        public static IntPtr Func(IntPtr instance, int slot)
        {
            IntPtr vtable = Marshal.ReadIntPtr(instance);
            return Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
        }

        public static int FindSlotByName(IntPtr vtable, int expected, int radius, string method)
        {
            List<int> candidates = new List<int>();
            candidates.Add(expected);
            for (int d = 1; d <= radius; d++)
            {
                if (expected + d >= 0)
                    candidates.Add(expected + d);
                if (expected - d >= 0)
                    candidates.Add(expected - d);
            }
            foreach (int slot in candidates)
            {
                if (SlotIsNamed(vtable, slot, method))
                    return slot;
            }
            return -1;
        }

        /// <summary>Ayni ismi tasiyan tum slotlar (artan sirada).</summary>
        public static List<int> FindAllSlotsByName(IntPtr vtable, int count, string method)
        {
            List<int> result = new List<int>();
            for (int slot = 0; slot < count; slot++)
            {
                if (SlotIsNamed(vtable, slot, method))
                    result.Add(slot);
            }
            return result;
        }

        public static bool SlotIsNamed(IntPtr vtable, int slot, string method)
        {
            IntPtr stub = ReadSlot(vtable, slot);
            if (stub == IntPtr.Zero)
                return false;
            return StubNames(stub, method);
        }

        private static IntPtr ReadSlot(IntPtr vtable, int slot)
        {
            byte[] entry = ReadMemory(vtable + slot * IntPtr.Size, IntPtr.Size);
            if (entry == null)
                return IntPtr.Zero;
            if (IntPtr.Size == 8)
                return new IntPtr(BitConverter.ToInt64(entry, 0));
            return new IntPtr(BitConverter.ToInt32(entry, 0));
        }

        private static bool StubNames(IntPtr stub, string method)
        {
            byte[] code = ReadMemory(stub, StubScanLen);
            if (code == null)
                return false;
            byte[] needle = Encoding.ASCII.GetBytes(method + "\0");
            int seen = 0;
            foreach (KeyValuePair<int, int> lea in RipLeas(code))
            {
                if (seen >= 2)
                    break;
                seen++;
                long target = (long)stub + lea.Key + 7 + lea.Value;
                byte[] found = ReadMemory(new IntPtr(target), needle.Length);
                if (found != null && BytesEqual(found, needle))
                    return true;
            }
            return false;
        }

        public static ArgShape GetArgShape(IntPtr vtable, int slot)
        {
            IntPtr stub = ReadSlot(vtable, slot);
            if (stub == IntPtr.Zero)
                return null;
            byte[] code = ReadMemory(stub, StubScanLen);
            if (code == null)
                return null;
            return ArgShapeIn(code);
        }

        private static ArgShape ArgShapeIn(byte[] code)
        {
            int end = -1;
            foreach (KeyValuePair<int, int> lea in RipLeas(code))
            {
                end = lea.Key;
                break;
            }
            if (end < 0)
                return null;

            List<int[]> guards = GuardStores(code, end);
            if (guards.Count != 2)
                return null;
            int argsStart = guards[0][1];
            int argsEnd = guards[1][0];
            if (argsStart > argsEnd)
                return null;

            ArgShape shape = new ArgShape();
            int firstWidthOffset = -1;
            foreach (KeyValuePair<int, uint> w in WidthImmediates(code, argsStart, argsEnd))
            {
                if (firstWidthOffset < 0)
                    firstWidthOffset = w.Key;
                shape.Widths.Add(w.Value);
            }
            if (firstWidthOffset < 0)
                return null;
            shape.FirstByRef = HasDerefLoad(code, argsStart, argsStart + firstWidthOffset);
            return shape;
        }

        /// <summary>lea r64, [rip + disp32] komutlari: (konum, disp32).</summary>
        private static IEnumerable<KeyValuePair<int, int>> RipLeas(byte[] code)
        {
            for (int i = 0; i + 7 <= code.Length; i++)
            {
                byte b0 = code[i];
                if ((b0 == 0x48 || b0 == 0x4c) && code[i + 1] == 0x8d && (code[i + 2] & 0xc7) == 0x05)
                {
                    int disp = BitConverter.ToInt32(code, i + 3);
                    yield return new KeyValuePair<int, int>(i, disp);
                }
            }
        }

        /// <summary>mov dword [rsp|rbp + disp], imm32 seklindeki koruma sabitleri: (bas, bitis).</summary>
        private static List<int[]> GuardStores(byte[] code, int end)
        {
            List<int[]> result = new List<int[]>();
            for (int i = 0; i + 2 < end; i++)
            {
                byte op = code[i];
                byte modrm = code[i + 1];
                if (op != 0xc7 || ((modrm >> 3) & 7) != 0)
                    continue;

                int md = modrm >> 6;
                int rm = modrm & 7;
                int b;
                if (rm == 4 && code[i + 2] == 0x24)
                    b = 3;
                else if (rm == 5)
                    b = 2;
                else
                    continue;

                int disp;
                if (md == 1)
                    disp = 1;
                else if (md == 2)
                    disp = 4;
                else
                    continue;

                int immAt = i + b + disp;
                if (immAt + 4 > code.Length)
                    continue;
                uint imm = BitConverter.ToUInt32(code, immAt);
                if (imm >= 0x10000)
                    result.Add(new int[] { i, immAt + 4 });
            }
            return result;
        }

        /// <summary>mov r8d, imm32 kalibi: serilestirilen genislikler.</summary>
        private static IEnumerable<KeyValuePair<int, uint>> WidthImmediates(byte[] code, int start, int end)
        {
            for (int i = start; i + 6 <= end; i++)
            {
                if (code[i] == 0x41 && code[i + 1] == 0xb8)
                {
                    uint imm = BitConverter.ToUInt32(code, i + 2);
                    yield return new KeyValuePair<int, uint>(i, imm);
                }
            }
        }

        /// <summary>mov r64, [reg] - isaretci argumanin okunmasi (rsp/rbp tabanlari sayilmaz).</summary>
        private static bool HasDerefLoad(byte[] code, int start, int end)
        {
            for (int i = start; i + 3 <= end; i++)
            {
                byte rex = code[i];
                if (rex != 0x48 && rex != 0x49 && rex != 0x4c && rex != 0x4d)
                    continue;
                if (code[i + 1] != 0x8b)
                    continue;
                byte modrm = code[i + 2];
                int md = modrm >> 6;
                int rm = modrm & 7;
                if ((rm == 4 || rm == 5) && (rex & 1) == 0)
                    continue;
                int dispAt = rm == 4 ? 4 : 3;
                if (rm == 4)
                {
                    if (i + 3 >= code.Length || code[i + 3] != 0x24)
                        continue;
                }
                if (md == 0)
                {
                    if (rm != 5)
                        return true;
                }
                else if (md == 1)
                {
                    if (i + dispAt < code.Length && code[i + dispAt] == 0)
                        return true;
                }
            }
            return false;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
                return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }
            return true;
        }

        /// <summary>Kendi surecimizden guvenli okuma; erisilemeyen adreslerde null doner.</summary>
        public static byte[] ReadMemory(IntPtr address, int size)
        {
            if (address == IntPtr.Zero || size <= 0)
                return null;
            byte[] buffer = new byte[size];
            IntPtr read;
            bool ok = NativeMethods.ReadProcessMemory(
                NativeMethods.GetCurrentProcess(), address, buffer, new IntPtr(size), out read);
            if (!ok || read.ToInt64() != size)
                return null;
            return buffer;
        }
    }
}
