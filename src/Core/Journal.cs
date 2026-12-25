using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Intercolonial.Core
{
    /// <summary>
    /// As últimas linhas do que aconteceu na partida, para copiar e mandar a quem for investigar um problema.
    /// Nada que identifique alguém sai daqui: ver <see cref="Clean"/>.
    /// </summary>
    public static class Journal
    {
        const int Keep = 400;
        static readonly Queue<string> lines = new Queue<string>();
        static string last = ""; static int again;

        /// <summary>Pode ser chamado de qualquer thread.</summary>
        public static void Add(string text)
        {
            lock (lines)
            {
                if (text == last) { again++; return; } // um erro repetido não apaga o resto da história
                Repeat(); last = text; Push(text);
            }
        }

        static void Repeat() { if (again > 0) Push("(a linha anterior se repetiu " + again + " vezes)"); again = 0; }

        static void Push(string text)
        {
            lines.Enqueue(System.DateTime.Now.ToString("HH:mm:ss ") + (text.Length > 1500 ? text.Substring(0, 1500) + "..." : text));
            while (lines.Count > Keep) lines.Dequeue();
        }

        /// <summary>Todos os nomes que já passaram por aqui: quem saiu da sala também não pode aparecer.</summary>
        static readonly List<string> known = new List<string>();
        public static void Know(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            lock (known) if (!known.Contains(name)) { known.Add(name); if (known.Count > 500) known.RemoveAt(0); }
        }

        /// <param name="names">Nomes de jogadores e colônias, na ordem da sala.</param>
        public static string Report(string head, IEnumerable<string> names)
        {
            string all; lock (lines) { Repeat(); all = string.Join("\n", lines); }
            lock (known) names = names.Concat(known).ToList();
            return Clean(head + "\n\n" + all, names);
        }

        /// <summary>Tira nomes, IPs, números da Steam e a pasta do usuário.</summary>
        public static string Clean(string text, IEnumerable<string> names)
        {
            int i = 0;
            foreach (var n in names.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().Select(n => new KeyValuePair<string, int>(n, ++i)).OrderByDescending(n => n.Key.Length))
                foreach (var form in new[] { n.Key, Codec.Safe(n.Key) }) // como veio, e como aparece nas telas
                    text = Regex.Replace(text, @"(?<!\w)" + Regex.Escape(form) + @"(?!\w)", "<nome " + n.Value + ">");
            text = Regex.Replace(text, @"([\\/](?:Users|home)[\\/])[^\\/\r\n]+", "$1<usuário>", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, @"\b\d{1,3}(\.\d{1,3}){3}\b", "<ip>");
            return Regex.Replace(text, @"\b\d{9,}(\d{3})\b", "#$1");
        }
    }
}
