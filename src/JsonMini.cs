using System;
using System.Globalization;
using System.Text;

namespace PCMonitor
{
    static class JsonMini
    {
        public static int FindBalancedEnd(string s, int openIdx, char openCh, char closeCh)
        {
            if (string.IsNullOrEmpty(s) || openIdx < 0 || openIdx >= s.Length || s[openIdx] != openCh)
            {
                return -1;
            }
            int depth = 0;
            bool inStr = false;
            bool esc = false;
            for (int i = openIdx; i < s.Length; i++)
            {
                char ch = s[i];
                if (inStr)
                {
                    if (esc)
                    {
                        esc = false;
                    }
                    else if (ch == '\\')
                    {
                        esc = true;
                    }
                    else if (ch == '"')
                    {
                        inStr = false;
                    }
                }
                else
                {
                    if (ch == '"')
                    {
                        inStr = true;
                    }
                    else if (ch == openCh)
                    {
                        depth++;
                    }
                    else if (ch == closeCh)
                    {
                        depth--;
                        if (depth == 0) return i;
                    }
                }
            }
            return -1;
        }

        private static string DecodeStringAt(string s, int quoteIdx, out int endQuoteIdx)
        {
            endQuoteIdx = -1;
            if (string.IsNullOrEmpty(s) || quoteIdx < 0 || quoteIdx >= s.Length || s[quoteIdx] != '"')
            {
                return null;
            }
            int p = quoteIdx + 1;
            StringBuilder sb = new StringBuilder();
            while (p < s.Length)
            {
                char ch = s[p++];
                if (ch == '"')
                {
                    endQuoteIdx = p - 1;
                    return sb.ToString();
                }
                if (ch == '\\' && p < s.Length)
                {
                    char esc = s[p++];
                    if (esc == '"' || esc == '\\' || esc == '/') sb.Append(esc);
                    else if (esc == 'n') sb.Append('\n');
                    else if (esc == 'r') sb.Append('\r');
                    else if (esc == 't') sb.Append('\t');
                    else if (esc == 'b') sb.Append('\b');
                    else if (esc == 'f') sb.Append('\f');
                    else if (esc == 'u' && p + 4 <= s.Length)
                    {
                        int code;
                        if (int.TryParse(s.Substring(p, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                        {
                            sb.Append((char)code);
                        }
                        p += 4;
                    }
                    else sb.Append(esc);
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return null;
        }

        public static int FindTopLevelKeyValueStart(string jsonObj, string key)
        {
            if (string.IsNullOrEmpty(jsonObj) || string.IsNullOrEmpty(key)) return -1;
            int len = jsonObj.Length;
            int start = 0;
            while (start < len && char.IsWhiteSpace(jsonObj[start])) start++;
            if (start >= len || jsonObj[start] != '{') return -1;

            int depth = 1;
            int i = start + 1;
            while (i < len)
            {
                char ch = jsonObj[i];
                if (char.IsWhiteSpace(ch))
                {
                    i++;
                    continue;
                }
                if (ch == '{' || ch == '[')
                {
                    depth++;
                    i++;
                    continue;
                }
                if (ch == '}' || ch == ']')
                {
                    depth--;
                    if (depth <= 0) break;
                    i++;
                    continue;
                }
                if (ch == '"')
                {
                    int endQuote;
                    string str = DecodeStringAt(jsonObj, i, out endQuote);
                    if (endQuote < 0) return -1;
                    i = endQuote + 1;
                    if (depth == 1)
                    {
                        int p = i;
                        while (p < len && char.IsWhiteSpace(jsonObj[p])) p++;
                        if (p < len && jsonObj[p] == ':')
                        {
                            if (string.Equals(str, key, StringComparison.OrdinalIgnoreCase))
                            {
                                p++;
                                while (p < len && char.IsWhiteSpace(jsonObj[p])) p++;
                                return p < len ? p : -1;
                            }
                            i = p + 1;
                        }
                    }
                    continue;
                }
                i++;
            }
            return -1;
        }

        public static string ExtractString(string jsonObj, string key)
        {
            int p = FindTopLevelKeyValueStart(jsonObj, key);
            if (p < 0 || p >= jsonObj.Length || jsonObj[p] != '"') return null;
            int endQuote;
            return DecodeStringAt(jsonObj, p, out endQuote);
        }
    }
}
