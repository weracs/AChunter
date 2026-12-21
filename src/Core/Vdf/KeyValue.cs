using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Achunter.Core.Vdf
{
    public enum KvType : byte
    {
        None = 0,
        String = 1,
        Int32 = 2,
        Float32 = 3,
        Pointer = 4,
        WideString = 5,
        Color = 6,
        UInt64 = 7,
        End = 8
    }

    /// <summary>Valve KeyValues dugumu (metin veya ikili VDF).</summary>
    public sealed class KvNode
    {
        public string Name { get; private set; }
        public KvType Type { get; set; }
        public string StringValue { get; set; }
        public int IntValue { get; set; }
        public float FloatValue { get; set; }
        public ulong UInt64Value { get; set; }
        public List<KvNode> Children { get; private set; }

        public KvNode(string name)
        {
            Name = name;
            Type = KvType.None;
            Children = new List<KvNode>();
        }

        public KvNode(string name, string value) : this(name)
        {
            Type = KvType.String;
            StringValue = value;
        }

        public KvNode(string name, int value) : this(name)
        {
            Type = KvType.Int32;
            IntValue = value;
        }

        public KvNode Add(KvNode child)
        {
            Children.Add(child);
            return this;
        }

        public KvNode Get(string name)
        {
            for (int i = 0; i < Children.Count; i++)
            {
                if (string.Equals(Children[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    return Children[i];
            }
            return null;
        }

        public IEnumerable<KvNode> GetAll(string name)
        {
            for (int i = 0; i < Children.Count; i++)
            {
                if (string.Equals(Children[i].Name, name, StringComparison.OrdinalIgnoreCase))
                    yield return Children[i];
            }
        }

        public bool Has(string name)
        {
            return Get(name) != null;
        }

        public string GetString(string name, string defaultValue)
        {
            KvNode n = Get(name);
            return n == null ? defaultValue : n.AsString(defaultValue);
        }

        public int GetInt(string name, int defaultValue)
        {
            KvNode n = Get(name);
            return n == null ? defaultValue : n.AsInt(defaultValue);
        }

        public string AsString(string defaultValue)
        {
            switch (Type)
            {
                case KvType.String:
                    return StringValue ?? defaultValue;
                case KvType.Int32:
                    return IntValue.ToString(CultureInfo.InvariantCulture);
                case KvType.Float32:
                    return FloatValue.ToString(CultureInfo.InvariantCulture);
                case KvType.UInt64:
                    return UInt64Value.ToString(CultureInfo.InvariantCulture);
                case KvType.Color:
                case KvType.Pointer:
                    return IntValue.ToString(CultureInfo.InvariantCulture);
                default:
                    return defaultValue;
            }
        }

        public int AsInt(int defaultValue)
        {
            switch (Type)
            {
                case KvType.Int32:
                    return IntValue;
                case KvType.UInt64:
                    return unchecked((int)UInt64Value);
                case KvType.Float32:
                    return (int)FloatValue;
                case KvType.String:
                    {
                        int v;
                        return int.TryParse(StringValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : defaultValue;
                    }
                default:
                    return defaultValue;
            }
        }

        public ulong AsUInt64(ulong defaultValue)
        {
            switch (Type)
            {
                case KvType.UInt64:
                    return UInt64Value;
                case KvType.Int32:
                    return unchecked((ulong)IntValue);
                case KvType.String:
                    {
                        ulong v;
                        return ulong.TryParse(StringValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : defaultValue;
                    }
                default:
                    return defaultValue;
            }
        }

        public float AsFloat(float defaultValue)
        {
            switch (Type)
            {
                case KvType.Float32:
                    return FloatValue;
                case KvType.Int32:
                    return IntValue;
                case KvType.String:
                    {
                        float v;
                        return float.TryParse(StringValue, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : defaultValue;
                    }
                default:
                    return defaultValue;
            }
        }

        public override string ToString()
        {
            if (Children.Count == 0 && Type != KvType.None)
                return Name + " = " + AsString("");
            return Name;
        }
    }

    /// <summary>Metin VDF (ACF, libraryfolders.vdf, config.vdf ...) okuyucu.</summary>
    public static class KvText
    {
        public static KvNode ParseFile(string path)
        {
            return Parse(File.ReadAllText(path, Encoding.UTF8));
        }

        public static KvNode Parse(string text)
        {
            KvNode root = new KvNode("<root>");
            Stack<KvNode> stack = new Stack<KvNode>();
            stack.Push(root);
            int i = 0;
            while (true)
            {
                SkipTrivia(text, ref i);
                if (i >= text.Length)
                    break;

                char c = text[i];
                if (c == '}')
                {
                    i++;
                    if (stack.Count > 1)
                        stack.Pop();
                    continue;
                }
                if (c == '{')
                {
                    i++;
                    continue;
                }

                string key = ReadToken(text, ref i);
                if (key == null)
                    break;

                SkipTrivia(text, ref i);
                if (i < text.Length && text[i] == '{')
                {
                    i++;
                    KvNode node = new KvNode(key);
                    stack.Peek().Children.Add(node);
                    stack.Push(node);
                }
                else
                {
                    string value = ReadToken(text, ref i);
                    stack.Peek().Children.Add(new KvNode(key, value ?? ""));
                }
            }
            return root;
        }

        private static void SkipTrivia(string text, ref int i)
        {
            while (i < text.Length)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                }
                else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
                {
                    while (i < text.Length && text[i] != '\n')
                        i++;
                }
                else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < text.Length && !(text[i] == '*' && text[i + 1] == '/'))
                        i++;
                    i = Math.Min(i + 2, text.Length);
                }
                else
                {
                    break;
                }
            }
        }

        private static string ReadToken(string text, ref int i)
        {
            if (i >= text.Length)
                return null;

            if (text[i] == '"')
            {
                i++;
                StringBuilder sb = new StringBuilder();
                while (i < text.Length)
                {
                    char c = text[i];
                    if (c == '\\' && i + 1 < text.Length)
                    {
                        char n = text[i + 1];
                        switch (n)
                        {
                            case 'n': sb.Append('\n'); break;
                            case 't': sb.Append('\t'); break;
                            case 'r': sb.Append('\r'); break;
                            case '\\': sb.Append('\\'); break;
                            case '"': sb.Append('"'); break;
                            default: sb.Append('\\'); sb.Append(n); break;
                        }
                        i += 2;
                    }
                    else if (c == '"')
                    {
                        i++;
                        break;
                    }
                    else
                    {
                        sb.Append(c);
                        i++;
                    }
                }
                return sb.ToString();
            }

            int start = i;
            while (i < text.Length)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c) || c == '{' || c == '}' || c == '"')
                    break;
                i++;
            }
            if (i == start)
                return null;
            return text.Substring(start, i - start);
        }
    }

    /// <summary>Ikili VDF (appinfo.vdf govdesi, UserGameStatsSchema_*.bin ...) okuyucu.</summary>
    public static class KvBinary
    {
        public static KvNode ParseFile(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            int pos = 0;
            return Parse(data, ref pos);
        }

        public static KvNode Parse(byte[] data, ref int pos)
        {
            KvNode root = new KvNode("<root>");
            ParseInto(root, data, ref pos);
            return root;
        }

        /// <summary>Yalnizca ilk ust duzey girdiyi okur (sonda cop veri olsa bile).</summary>
        public static KvNode ParseFirst(byte[] data, ref int pos)
        {
            KvNode root = new KvNode("<root>");
            ParseEntry(root, data, ref pos);
            return root;
        }

        private static bool ParseEntry(KvNode parent, byte[] data, ref int pos)
        {
            if (pos >= data.Length)
                return false;

            KvType type = (KvType)data[pos++];
            if (type == KvType.End)
                return false;

            string name = ReadCString(data, ref pos);
            KvNode node = new KvNode(name);
            node.Type = type;

            switch (type)
            {
                case KvType.None:
                    ParseInto(node, data, ref pos);
                    break;
                case KvType.String:
                    node.StringValue = ReadCString(data, ref pos);
                    break;
                case KvType.Int32:
                    node.IntValue = ReadInt32(data, ref pos);
                    break;
                case KvType.Float32:
                    node.FloatValue = BitConverter.ToSingle(data, pos);
                    pos += 4;
                    break;
                case KvType.UInt64:
                    node.UInt64Value = BitConverter.ToUInt64(data, pos);
                    pos += 8;
                    break;
                case KvType.Color:
                case KvType.Pointer:
                    node.IntValue = ReadInt32(data, ref pos);
                    break;
                case KvType.WideString:
                    // eski semalarda gorulebilir: UTF-16 null sonlandirmali
                    {
                        int start = pos;
                        while (pos + 1 < data.Length && !(data[pos] == 0 && data[pos + 1] == 0))
                            pos += 2;
                        node.StringValue = Encoding.Unicode.GetString(data, start, pos - start);
                        pos = Math.Min(pos + 2, data.Length);
                    }
                    break;
                default:
                    // bilinmeyen tur: sessizce dur (kismi agac korunur)
                    return false;
            }
            parent.Children.Add(node);
            return true;
        }

        private static void ParseInto(KvNode parent, byte[] data, ref int pos)
        {
            while (ParseEntry(parent, data, ref pos))
            {
            }
        }

        public static string ReadCString(byte[] data, ref int pos)
        {
            int start = pos;
            while (pos < data.Length && data[pos] != 0)
                pos++;
            string s = Encoding.UTF8.GetString(data, start, pos - start);
            if (pos < data.Length)
                pos++; // null
            return s;
        }

        private static int ReadInt32(byte[] data, ref int pos)
        {
            int v = BitConverter.ToInt32(data, pos);
            pos += 4;
            return v;
        }
    }
}
