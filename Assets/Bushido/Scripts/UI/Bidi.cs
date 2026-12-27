using System;

namespace Bushido
{
    /// Logical to visual order for one right-to-left line: the Unicode bidi algorithm (W, N, I and L rules)
    /// with an RTL base and no explicit embeddings. No engine types, so it can be tested outside Unity.
    /// One deliberate deviation: a sign directly before a number (+10, -5, ×3) stays on its left, as people expect.
    public static class Bidi
    {
        enum T : byte { R, L, EN, ES, ET, CS, WS, ON }

        static T[] types = new T[128];
        static bool[] bracketDone = new bool[128];
        static readonly int[] stack = new int[32];

        /// Writes the visual line into dst (at least len long) and returns its length; niqqud and bidi marks are dropped.
        public static int Reorder(char[] src, int start, int len, char[] dst)
        {
            int n = 0;
            for (int i = 0; i < len; i++) if (!Dropped(src[start + i])) dst[n++] = src[start + i];
            if (n == 0) return 0;
            if (types.Length < n) { Array.Resize(ref types, n * 2); Array.Resize(ref bracketDone, n * 2); }
            Resolve(dst, n);

            for (int i = 0; i < n; i++) if (types[i] == T.R) dst[i] = Mirror(dst[i]);
            Array.Reverse(dst, 0, n);
            Array.Reverse(types, 0, n);
            for (int i = 0; i < n;)
            {
                if (types[i] == T.R) { i++; continue; }
                int s = i;
                while (i < n && types[i] != T.R) i++;
                Array.Reverse(dst, s, i - s);
            }
            return n;
        }

        // Leaves every type as R (level 1) or as L/EN (level 2)
        static void Resolve(char[] s, int n)
        {
            for (int i = 0; i < n; i++) types[i] = Classify(s[i]);

            for (int i = 0; i + 1 < n; i++)
                if (IsSign(s[i]) && types[i + 1] == T.EN && (i == 0 || types[i - 1] == T.WS || IsOpen(s[i - 1])))
                    types[i] = T.EN;

            for (int i = 1; i + 1 < n; i++) // W4
                if ((types[i] == T.ES || types[i] == T.CS) && types[i - 1] == T.EN && types[i + 1] == T.EN) types[i] = T.EN;

            for (int i = 0; i < n;) // W5
            {
                if (types[i] != T.ET) { i++; continue; }
                int a = i;
                while (i < n && types[i] == T.ET) i++;
                if ((a > 0 && types[a - 1] == T.EN) || (i < n && types[i] == T.EN))
                    for (int k = a; k < i; k++) types[k] = T.EN;
            }

            T strong = T.R;
            for (int i = 0; i < n; i++) // W6, W7
            {
                if (types[i] == T.R || types[i] == T.L) strong = types[i];
                else if (types[i] == T.EN) { if (strong == T.L) types[i] = T.L; }
                else types[i] = T.ON;
            }

            Brackets(s, n);

            for (int i = 0; i < n;) // N1, N2
            {
                if (types[i] != T.ON) { i++; continue; }
                int a = i;
                while (i < n && types[i] == T.ON) i++;
                bool ltr = a > 0 && types[a - 1] == T.L && i < n && types[i] == T.L;
                for (int k = a; k < i; k++) types[k] = ltr ? T.L : T.R;
            }
        }

        // N0: both brackets of a pair take the same direction
        static void Brackets(char[] s, int n)
        {
            for (int i = 0; i < n; i++) bracketDone[i] = false;
            for (int open = 0; open < n; open++)
            {
                if (types[open] != T.ON || bracketDone[open] || !IsOpen(s[open])) continue;
                int close = FindClose(s, n, open);
                if (close < 0) continue;
                bracketDone[open] = true;
                bool r = false, l = false;
                for (int k = open + 1; k < close; k++)
                {
                    if (types[k] == T.L) l = true;
                    else if (types[k] != T.ON) r = true;
                }
                if (!r && !l) continue;
                T dir = T.R;
                if (!r)
                    for (int k = open - 1; k >= 0; k--)
                        if (types[k] != T.ON) { dir = types[k] == T.L ? T.L : T.R; break; }
                types[open] = types[close] = dir;
            }
        }

        static int FindClose(char[] s, int n, int open)
        {
            int depth = 0;
            for (int i = open; i < n; i++)
            {
                if (types[i] != T.ON) continue;
                if (IsOpen(s[i])) { if (depth == stack.Length) return -1; stack[depth++] = i; }
                else if (IsClose(s[i]))
                {
                    int d = depth - 1;
                    while (d >= 0 && Mirror(s[stack[d]]) != s[i]) d--;
                    if (d < 0) continue;
                    if (d == 0) return i;
                    depth = d;
                }
            }
            return -1;
        }

        static T Classify(char c)
        {
            if (c >= '0' && c <= '9') return T.EN;
            if (c >= '֐' && c <= '׿' || c >= 'יִ' && c <= 'ﭏ' && c != '﬩') return T.R;
            switch (c)
            {
                case '+': case '-': case '−': case '﬩': return T.ES;
                case '%': case '#': case '$': case '₪': case '€': case '£':
                case '°': case '±': case '‰': return T.ET;
                case ',': case '.': case ':': case '/': case ' ': return T.CS;
                case ' ': case '\t': return T.WS;
            }
            return char.IsLetter(c) ? T.L : T.ON;
        }

        static bool IsSign(char c) => c == '+' || c == '-' || c == '−' || c == '×' || c == '±';
        static bool IsOpen(char c) => c == '(' || c == '[' || c == '{';
        static bool IsClose(char c) => c == ')' || c == ']' || c == '}';

        static bool Dropped(char c) =>
            c >= '֑' && c <= 'ׇ' && c != '־' && c != '׀' && c != '׃' && c != '׆'
            || c == '‎' || c == '‏' || c >= '‪' && c <= '‮' || c >= '⁦' && c <= '⁩' || c == '\r';

        static char Mirror(char c)
        {
            switch (c)
            {
                case '(': return ')';
                case ')': return '(';
                case '[': return ']';
                case ']': return '[';
                case '{': return '}';
                case '}': return '{';
                case '<': return '>';
                case '>': return '<';
                case '«': return '»';
                case '»': return '«';
                case '≤': return '≥';
                case '≥': return '≤';
            }
            return c;
        }
    }
}
