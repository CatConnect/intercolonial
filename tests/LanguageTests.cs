using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Intercolonial.Core;

/// <summary>Todo texto do jogador existe em inglês, com os mesmos espaços para nomes e números.</summary>
static class LanguageTests
{
    public static void Run(Action<bool, string> Ok)
    {
        string dir = AppContext.BaseDirectory; while (dir != null && !File.Exists(Path.Combine(dir, "Intercolonial.csproj"))) dir = Path.GetDirectoryName(dir);
        if (dir == null) { Ok(false, "não achei o código para conferir os textos"); return; }
        var used = new HashSet<string>(Tuning.All);
        foreach (var f in Directory.GetFiles(Path.Combine(dir, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("Dev")))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "L\\.T\\(\"((?:[^\"\\\\]|\\\\.)*)\"")) used.Add(Regex.Unescape(m.Groups[1].Value));
        var missing = used.Where(t => !English.Table.ContainsKey(t)).ToList(); var stale = English.Table.Keys.Where(t => !used.Contains(t)).ToList();
        foreach (var t in missing) Console.WriteLine("  sem inglês: " + t); foreach (var t in stale) Console.WriteLine("  sobrando: " + t);
        Ok(used.Count > 400 && missing.Count == 0 && stale.Count == 0, $"os {used.Count} textos existem em inglês");
        string Holes(string t) => string.Join(",", Regex.Matches(t, "\\{\\w+\\}").Select(m => m.Value).Distinct().OrderBy(x => x));
        var wrong = English.Table.Where(t => Holes(t.Key) != Holes(t.Value) || Regex.IsMatch(t.Value, "[ãõçáéíóúâêô]")).ToList(); foreach (var t in wrong) Console.WriteLine("  diferente: " + t.Key);
        Ok(wrong.Count == 0, "com os mesmos nomes e números no meio");
        var before = L.Portuguese; L.Portuguese = () => false; bool en = L.T("Aceitar") == "Accept" && L.T("Falta {0} lá. A ajuda chega em instantes, e nada volta em troca.", "x").Contains(" x."); L.Portuguese = before;
        Ok(en && L.T("Aceitar") == "Aceitar", "o idioma muda conforme o jogo");
    }
}
