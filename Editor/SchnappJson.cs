using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Eigensoundlab.Schnapp.Editor
{
    /// <summary>Ordered JSON object. Null values, empty strings and empty collections are skipped.</summary>
    internal sealed class JObj : IEnumerable<KeyValuePair<string, object>>
    {
        readonly List<KeyValuePair<string, object>> m_Items = new List<KeyValuePair<string, object>>();

        public int Count => m_Items.Count;

        public JObj Set(string key, object value)
        {
            Remove(key);
            if (value == null)
                return this;
            if (value is string s && s.Length == 0)
                return this;
            if (value is JObj o && o.Count == 0)
                return this;
            if (value is ICollection c && c.Count == 0)
                return this;
            m_Items.Add(new KeyValuePair<string, object>(key, value));
            return this;
        }

        public object Get(string key)
        {
            foreach (var item in m_Items)
            {
                if (item.Key == key)
                    return item.Value;
            }
            return null;
        }

        public bool Remove(string key)
        {
            int index = m_Items.FindIndex(item => item.Key == key);
            if (index < 0)
                return false;
            m_Items.RemoveAt(index);
            return true;
        }

        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() => m_Items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    /// <summary>Minimal JSON writer: invariant culture, 2-space indent, arrays of plain values on one line.</summary>
    internal static class SchnappJson
    {
        public static string Write(object value)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        static void WriteValue(StringBuilder sb, object value, int indent)
        {
            switch (value)
            {
                case null:
                    sb.Append("null");
                    return;
                case string s:
                    WriteString(sb, s);
                    return;
                case bool b:
                    sb.Append(b ? "true" : "false");
                    return;
                case Enum e:
                    WriteString(sb, e.ToString());
                    return;
                case float f:
                    if (float.IsNaN(f) || float.IsInfinity(f))
                        sb.Append("null");
                    else
                        sb.Append(f.ToString("R", CultureInfo.InvariantCulture));
                    return;
                case double d:
                    if (double.IsNaN(d) || double.IsInfinity(d))
                        sb.Append("null");
                    else
                        sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                    return;
                case decimal m:
                    sb.Append(m.ToString(CultureInfo.InvariantCulture));
                    return;
                case Vector2 v2:
                    WriteArray(sb, new object[] { v2.x, v2.y }, indent);
                    return;
                case Vector3 v3:
                    WriteArray(sb, new object[] { v3.x, v3.y, v3.z }, indent);
                    return;
                case Vector4 v4:
                    WriteArray(sb, new object[] { v4.x, v4.y, v4.z, v4.w }, indent);
                    return;
                case Quaternion q:
                    WriteArray(sb, new object[] { q.x, q.y, q.z, q.w }, indent);
                    return;
                case Color color:
                    WriteArray(sb, new object[] { color.r, color.g, color.b, color.a }, indent);
                    return;
                case JObj obj:
                    WriteObject(sb, obj, indent);
                    return;
                case IDictionary dictionary:
                    var converted = new JObj();
                    foreach (DictionaryEntry entry in dictionary)
                        converted.Set(Convert.ToString(entry.Key, CultureInfo.InvariantCulture), entry.Value);
                    WriteObject(sb, converted, indent);
                    return;
                case IEnumerable list:
                    WriteArray(sb, list, indent);
                    return;
            }

            if (value is IConvertible convertible)
            {
                switch (convertible.GetTypeCode())
                {
                    case TypeCode.SByte:
                    case TypeCode.Byte:
                    case TypeCode.Int16:
                    case TypeCode.UInt16:
                    case TypeCode.Int32:
                    case TypeCode.UInt32:
                    case TypeCode.Int64:
                    case TypeCode.UInt64:
                        sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                        return;
                }
            }

            WriteString(sb, Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        static void WriteObject(StringBuilder sb, JObj obj, int indent)
        {
            if (obj.Count == 0)
            {
                sb.Append("{}");
                return;
            }
            sb.Append("{\n");
            int i = 0;
            foreach (var item in obj)
            {
                Indent(sb, indent + 1);
                WriteString(sb, item.Key);
                sb.Append(": ");
                WriteValue(sb, item.Value, indent + 1);
                if (++i < obj.Count)
                    sb.Append(',');
                sb.Append('\n');
            }
            Indent(sb, indent);
            sb.Append('}');
        }

        static void WriteArray(StringBuilder sb, IEnumerable list, int indent)
        {
            var items = new List<object>();
            bool simple = true;
            foreach (var item in list)
            {
                items.Add(item);
                if (item is JObj || item is IDictionary || (item is IEnumerable && !(item is string)))
                    simple = false;
            }
            if (items.Count == 0)
            {
                sb.Append("[]");
                return;
            }
            if (simple)
            {
                sb.Append('[');
                for (int i = 0; i < items.Count; i++)
                {
                    if (i > 0)
                        sb.Append(", ");
                    WriteValue(sb, items[i], indent);
                }
                sb.Append(']');
                return;
            }
            sb.Append("[\n");
            for (int i = 0; i < items.Count; i++)
            {
                Indent(sb, indent + 1);
                WriteValue(sb, items[i], indent + 1);
                if (i < items.Count - 1)
                    sb.Append(',');
                sb.Append('\n');
            }
            Indent(sb, indent);
            sb.Append(']');
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20)
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        static void Indent(StringBuilder sb, int level) => sb.Append(' ', level * 2);
    }
}
