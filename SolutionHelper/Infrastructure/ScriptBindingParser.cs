using System.Text.RegularExpressions;

namespace SolutionHelper.Infrastructure;

static class ScriptBindingParser
{
    // 1) Достаём выражение ScriptBinding:
    // - либо '...'
    // - либо без кавычек: {kts:ScriptBinding ...}
    private static readonly Regex ScriptBindingExprRegex = new(
        @"^\s*\{\s*kts:ScriptBinding\s+(?:'(?<expr>[^']*)'|(?<expr>[^}]*?))\s*\}\s*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // 2) Достаём всё внутри круглых скобок: ( ... )
    // (без поддержки вложенных скобок, как правило этого достаточно)
    private static readonly Regex ParenRegex = new(
        @"\((?<val>[^()]*)\)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static IEnumerable<string> ExtractAllParenValues(string raw)
    {
        if (raw is null) yield break;

        var m = ScriptBindingExprRegex.Match(raw);
        if (!m.Success) yield break;

        var expr = m.Groups["expr"].Value;
        if (string.IsNullOrWhiteSpace(expr)) yield break;

        foreach (Match pm in ParenRegex.Matches(expr))
        {
            var v = pm.Groups["val"].Value.Trim();
            if (v.Length > 0)
                yield return v;
        }
    }
}