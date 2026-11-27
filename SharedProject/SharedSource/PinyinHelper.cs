using System.Diagnostics.CodeAnalysis;
using Microsoft.International.Converters.PinYinConverter;

namespace BetterFabricatorUI;

public static class PinyinHelper
{
    private static readonly Dictionary<char, List<string>> pinyinPrefixesCache = new();

    public static bool IsMatch(string pattern, string text, StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        if (string.IsNullOrEmpty(pattern) || string.IsNullOrEmpty(text)) { return false; }

        for (int start = 0; start < text.Length; start++)
        {
            if (TryMatchFromPosition(pattern, text, start, comparison)) { return true; }
        }

        return false;
    }

    private static bool TryMatchFromPosition(string pattern, string text, int start, StringComparison comparison)
    {
        int patIdx = 0;
        int textIdx = start;

        while (patIdx < pattern.Length && textIdx < text.Length)
        {
            if (string.Compare(pattern, patIdx, text, textIdx, length: 1, comparison) == 0)
            {
                patIdx++;
                textIdx++;
                continue;
            }

            if (ChineseCharOptimized.TryGet(text[textIdx], out ChineseChar? cc))
            {
                List<string> pinyinPrefixes = GetPinyinPrefixes(cc);
                string? matched = null;
                foreach (string prefix in pinyinPrefixes)
                {
                    if (patIdx + prefix.Length <= pattern.Length &&
                        string.Compare(pattern, patIdx, prefix, 0, prefix.Length, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        matched = prefix;
                        break;
                    }
                }
                if (matched == null) { return false; }
                patIdx += matched.Length;
                textIdx++;
                continue;
            }

            return false;
        }

        return patIdx == pattern.Length;
    }

    private static List<string> GetPinyinPrefixes(ChineseChar cc)
    {
        if (!pinyinPrefixesCache.TryGetValue(cc.ChineseCharacter, out List<string>? pinyinPrefixes))
        {
            HashSet<string> rawPrefixes = new();

            IEnumerable<string> pinyins = cc.Pinyins
                .Take(cc.PinyinCount)
                .Select(static py => py[..^1])
                .Distinct();

            foreach (string py in pinyins)
            {
                rawPrefixes.Add(py);

                if (TryGetInitialConsonant(py, out string? initial))
                {
                    rawPrefixes.Add(initial);
                    if (initial.Length > 1)
                    {
                        rawPrefixes.Add(py[0..1]);
                    }
                }
            }

            pinyinPrefixes = rawPrefixes.OrderDescending().ToList();
            pinyinPrefixesCache[cc.ChineseCharacter] = pinyinPrefixes;
        }

        return pinyinPrefixes;
    }

    private static bool TryGetInitialConsonant(string pinyin, [NotNullWhen(true)] out string? initial)
    {
        const string vowels = "aeiouv";
        int idx = -1;
        while (++idx < pinyin.Length && !vowels.Contains(pinyin[idx], StringComparison.OrdinalIgnoreCase)) ;

        if (idx > 0)
        {
            initial = pinyin[..idx];
            return true;
        }

        initial = null;
        return false;
    }
}

public static class ChineseCharOptimized
{
    private static readonly object dcl = new();
    private static readonly bool?[] validityCache = new bool?[char.MaxValue + 1];
    private static readonly ChineseChar?[] instanceCache = new ChineseChar?[char.MaxValue + 1];

    public static bool IsValid(char c) => TryGet(c, out _);

    public static bool TryGet(char c, [NotNullWhen(true)] out ChineseChar? chineseChar)
    {
        bool? valid = validityCache[c];
        if (!valid.HasValue)
        {
            lock (dcl)
            {
                valid = validityCache[c];
                if (!valid.HasValue)
                {
                    valid = ChineseChar.IsValidChar(c);
                    validityCache[c] = valid;
                }
            }
        }

        if (valid.Value)
        {
            if (instanceCache[c] is not { } instance)
            {
                lock (dcl)
                {
                    instance = instanceCache[c];
                    if (instance is null)
                    {
                        instance = new ChineseChar(c);
                        instanceCache[c] = instance;
                    }
                }
            }
            chineseChar = instance;
            return true;
        }

        chineseChar = null;
        return false;
    }
}
